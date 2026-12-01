using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Infrastructure.Persistence;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Makes a retried request safe. The <c>Idempotency-Key: &lt;uuid&gt;</c> header must be present (428) and a UUID
/// (400). The first answer (status + body, for statuses below 500) is stored for 24 hours per user: the same key with
/// the same request returns that stored answer without doing the action again; the same key with a different request
/// → 422 IDEMPOTENCY_KEY_REUSED.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireIdempotencyKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "Idempotency-Key";
    public const string KeyReused = "IDEMPOTENCY_KEY_REUSED";
    private const int MaxEndpointLength = 200;
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var key = ReadKey(http.Request);

        var services = http.RequestServices;
        if (services.GetRequiredService<ICurrentUser>().UserId is not { } userId)
        {
            await next().ConfigureAwait(false); // anonymous callers can't be told apart; nothing to store
            return;
        }

        var db = services.GetRequiredService<AppDbContext>();
        var now = services.GetRequiredService<IClock>().UtcNow.UtcDateTime;
        var endpoint = EndpointName(context);
        var hash = await RequestHashAsync(http.Request).ConfigureAwait(false);

        var stored = await FindStoredAsync(db, userId, key, now).ConfigureAwait(false);
        if (stored is not null)
        {
            context.Result = Replay(stored, hash, endpoint);
            return;
        }

        var executed = await next().ConfigureAwait(false);
        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            return; // failures are not stored: a retry runs again (nothing was done)
        }

        var (status, body) = Capture(executed.Result, services);
        if (status >= 500)
        {
            return;
        }

        var record = new IdempotencyRecord
        {
            UserId = userId,
            IdempotencyKey = key,
            Endpoint = endpoint,
            RequestHash = hash,
            ResponseStatus = (short)status,
            ResponseBodyJson = body,
            ExpiresAt = now.Add(KeepFor),
        };
        await StoreAsync(db, record).ConfigureAwait(false);
    }

    /// <summary>The key in its standard form. Missing → 428; not a UUID → 400.</summary>
    private static string ReadKey(HttpRequest request)
    {
        var key = request.Headers[HeaderName].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new AppException(ErrorKind.PreconditionRequired, ErrorCodes.IdempotencyKeyRequired,
                "This request needs an Idempotency-Key header.");
        }

        if (!Guid.TryParse(key, out var parsed))
        {
            throw new AppException(ErrorKind.BadRequest, ErrorCodes.BadRequest,
                "The Idempotency-Key header must be a UUID.");
        }

        return parsed.ToString("D");
    }

    /// <summary>Method and route template, e.g. "POST api/v{version:apiVersion}/uploads".</summary>
    private static string EndpointName(ActionExecutingContext context)
    {
        var request = context.HttpContext.Request;
        var route = context.ActionDescriptor.AttributeRouteInfo?.Template ?? request.Path.Value;
        var endpoint = request.Method + " " + route;
        return endpoint.Length > MaxEndpointLength ? endpoint[..MaxEndpointLength] : endpoint;
    }

    /// <summary>The stored answer for this key, if any. An expired one is deleted and treated as absent.</summary>
    private static async Task<IdempotencyRecord?> FindStoredAsync(AppDbContext db, long userId, string key,
        DateTime now)
    {
        var records = db.Set<IdempotencyRecord>();
        var stored = await records.AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.IdempotencyKey == key)
            .ConfigureAwait(false);
        if (stored is null || stored.ExpiresAt > now)
        {
            return stored;
        }

        await records
            .Where(r => r.UserId == userId && r.IdempotencyKey == key)
            .ExecuteDeleteAsync()
            .ConfigureAwait(false);
        return null;
    }

    private static async Task StoreAsync(AppDbContext db, IdempotencyRecord record)
    {
        db.Set<IdempotencyRecord>().Add(record);
        try
        {
            await db.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // A parallel request with the same key stored its answer first; ours already happened. Nothing else to do.
            db.ChangeTracker.Clear();
        }
    }

    private static IActionResult Replay(IdempotencyRecord stored, byte[] hash, string endpoint)
    {
        if (!CryptographicOperations.FixedTimeEquals(stored.RequestHash, hash) || stored.Endpoint != endpoint)
        {
            throw new AppException(ErrorKind.BusinessRule, KeyReused,
                "This Idempotency-Key was already used for a different request.");
        }

        if (stored.ResponseBodyJson is null)
        {
            return new StatusCodeResult(stored.ResponseStatus);
        }

        return new ContentResult
        {
            StatusCode = stored.ResponseStatus,
            Content = stored.ResponseBodyJson,
            ContentType = "application/json; charset=utf-8",
        };
    }

    private static (int Status, string? Body) Capture(IActionResult? result, IServiceProvider services)
    {
        var json = services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        return result switch
        {
            ObjectResult objectResult => (
                objectResult.StatusCode ?? StatusCodes.Status200OK,
                objectResult.Value is null
                    ? null
                    : JsonSerializer.Serialize(objectResult.Value, objectResult.Value.GetType(), json)),
            StatusCodeResult statusResult => (statusResult.StatusCode, null),
            _ => (StatusCodes.Status200OK, null),
        };
    }

    /// <summary>
    /// SHA-256 over method, path and body (the body was buffered by <see cref="IdempotencyBuffering"/>).
    /// </summary>
    private static async Task<byte[]> RequestHashAsync(HttpRequest request)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes(request.Method + " " + request.Path.Value + "\n"));
        if (request.HasFormContentType)
        {
            await AppendFormAsync(sha, request).ConfigureAwait(false);
        }
        else if (request.Body.CanSeek)
        {
            await AppendBodyAsync(sha, request.Body).ConfigureAwait(false);
        }

        return sha.GetHashAndReset();
    }

    /// <summary>
    /// Uploads: the multipart separator is random per attempt, so the fields and file contents are compared.
    /// </summary>
    private static async Task AppendFormAsync(IncrementalHash sha, HttpRequest request)
    {
        var form = await request.ReadFormAsync().ConfigureAwait(false);
        foreach (var field in form.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes(field.Key + "=" + field.Value + "\n"));
        }

        foreach (var file in form.Files.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes(file.Name + ":" + file.FileName + ":" + file.Length + "\n"));
            await using var content = file.OpenReadStream();
            sha.AppendData(await SHA256.HashDataAsync(content).ConfigureAwait(false));
        }
    }

    private static async Task AppendBodyAsync(IncrementalHash sha, Stream body)
    {
        body.Position = 0;
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            sha.AppendData(buffer, 0, read);
        }

        body.Position = 0;
    }
}
