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
/// Endpoint marked "Idempotency: required" (API_CONTRACT §7, NFR-REL-001). The <c>Idempotency-Key: &lt;uuid&gt;</c> header
/// must be present (428) and a UUID (400). The first answer (status + body, for statuses below 500) is stored for 24 h in
/// ops.IdempotencyRecords per user: the same key with the same request returns that stored answer without doing the action
/// again; the same key with a different request → 422 IDEMPOTENCY_KEY_REUSED.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireIdempotencyKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "Idempotency-Key";
    public const string KeyReused = "IDEMPOTENCY_KEY_REUSED";
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var key = http.Request.Headers[HeaderName].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new AppException(ErrorKind.PreconditionRequired, ErrorCodes.IdempotencyKeyRequired,
                "This request needs an Idempotency-Key header.");
        }

        if (!Guid.TryParse(key, out var parsed))
        {
            throw new AppException(ErrorKind.BadRequest, ErrorCodes.BadRequest, "The Idempotency-Key header must be a UUID.");
        }

        var services = http.RequestServices;
        if (services.GetRequiredService<ICurrentUser>().UserId is not { } userId)
        {
            await next().ConfigureAwait(false); // anonymous callers can't be told apart; nothing to store
            return;
        }

        key = parsed.ToString("D");
        var db = services.GetRequiredService<AppDbContext>();
        var now = services.GetRequiredService<IClock>().UtcNow.UtcDateTime;
        var endpoint = http.Request.Method + " " + (context.ActionDescriptor.AttributeRouteInfo?.Template ?? http.Request.Path.Value);
        if (endpoint.Length > 200)
        {
            endpoint = endpoint[..200];
        }

        var hash = await RequestHashAsync(http.Request).ConfigureAwait(false);
        var records = db.Set<IdempotencyRecord>();

        var stored = await records.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId && r.IdempotencyKey == key)
            .ConfigureAwait(false);
        if (stored is not null && stored.ExpiresAtUtc <= now)
        {
            await records.Where(r => r.UserId == userId && r.IdempotencyKey == key).ExecuteDeleteAsync().ConfigureAwait(false);
            stored = null;
        }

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

        records.Add(new IdempotencyRecord
        {
            UserId = userId, IdempotencyKey = key, Endpoint = endpoint, RequestHash = hash,
            ResponseStatus = (short)status, ResponseBodyJson = body, ExpiresAtUtc = now.Add(KeepFor),
        });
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

        return stored.ResponseBodyJson is null
            ? new StatusCodeResult(stored.ResponseStatus)
            : new ContentResult { StatusCode = stored.ResponseStatus, Content = stored.ResponseBodyJson, ContentType = "application/json; charset=utf-8" };
    }

    private static (int Status, string? Body) Capture(IActionResult? result, IServiceProvider services)
    {
        var json = services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        return result switch
        {
            ObjectResult o => (o.StatusCode ?? StatusCodes.Status200OK, o.Value is null ? null : JsonSerializer.Serialize(o.Value, o.Value.GetType(), json)),
            StatusCodeResult s => (s.StatusCode, null),
            _ => (StatusCodes.Status200OK, null),
        };
    }

    /// <summary>SHA-256 over method, path and body (the body was buffered by <see cref="IdempotencyBuffering"/>).</summary>
    private static async Task<byte[]> RequestHashAsync(HttpRequest request)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes(request.Method + " " + request.Path.Value + "\n"));
        if (request.HasFormContentType)
        {
            // Uploads: the multipart separator is random per attempt, so compare the fields and file contents instead.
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

            return sha.GetHashAndReset();
        }

        if (request.Body.CanSeek)
        {
            request.Body.Position = 0;
            var buffer = new byte[81920];
            int read;
            while ((read = await request.Body.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                sha.AppendData(buffer, 0, read);
            }

            request.Body.Position = 0;
        }

        return sha.GetHashAndReset();
    }
}

/// <summary>Keeps the request body re-readable when an Idempotency-Key is sent, so it can be hashed after model binding.</summary>
internal sealed class IdempotencyBuffering(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers.ContainsKey(RequireIdempotencyKeyAttribute.HeaderName))
        {
            context.Request.EnableBuffering(bufferThreshold: 64 * 1024, bufferLimit: 12 * 1024 * 1024);
        }

        return next(context);
    }
}
