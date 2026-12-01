using System.Globalization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.API.Files;

/// <summary>Uploads and signed file links (API_CONTRACT §10, API_AUTH_CATALOG_PROVIDERS §5).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix)]
public sealed class FilesController(FileService files) : ControllerBase
{
    private const long MaxRequestBytes = 11 * 1024 * 1024; // 10 MB PDF + form overhead

    /// <summary>Upload a file (multipart: <c>file</c>, <c>purpose</c>). Attach it later by its <c>uploadId</c>.</summary>
    [HttpPost("uploads")]
    [Authorize]
    [RequireIdempotencyKey]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<UploadResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UploadResult>> Upload(IFormFile? file, [FromForm] string? purpose,
        [FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        if (!Enum.TryParse<FilePurpose>(purpose, ignoreCase: false, out var parsed) || !Enum.IsDefined(parsed))
        {
            throw Invalid("purpose", "INVALID_FORMAT");
        }

        if (file is null || file.Length == 0)
        {
            throw Invalid("file", "REQUIRED");
        }

        if (parsed == FilePurpose.CategoryIcon && !User.HasClaim(AccessClaims.CurrentPermission, "catalog.manage"))
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "Only catalog staff can upload category icons.");
        }

        if (file.Length > FilesOptions.MaxPdfBytes)
        {
            throw new AppException(ErrorKind.PayloadTooLarge, FileService.FileTooLarge, "This file is too large.");
        }

        byte[] content;
        await using (var stream = file.OpenReadStream())
        {
            using var memory = new MemoryStream((int)file.Length);
            await stream.CopyToAsync(memory, ct).ConfigureAwait(false);
            content = memory.ToArray();
        }

        var result = await files.UploadAsync(parsed, file.FileName, content, currentUser.UserId!.Value, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>Short-lived signed link to view a file the caller may see (public images: anyone).</summary>
    [HttpGet("files/{fileId:guid}/view-link")]
    [AllowAnonymous]
    public async Task<ActionResult<FileLink>> ViewLink(Guid fileId, [FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        var permissions = User.FindAll(AccessClaims.CurrentPermission).Select(c => c.Value).ToHashSet();
        var link = await files.ViewLinkAsync(fileId, new FileViewer(currentUser.UserId, currentUser.Role, permissions), ct)
            .ConfigureAwait(false);
        return Ok(new { url = link.Url, expiresAtUtc = link.ExpiresAtUtc });
    }

    /// <summary>The file itself, for a valid signed link only. Read-only, shown inline.</summary>
    [HttpGet("files/content/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> Content(string token, CancellationToken ct)
    {
        var opened = await files.OpenSignedAsync(token, ct).ConfigureAwait(false);
        if (opened is not var (file, stream, expires))
        {
            throw AppException.NotFound();
        }

        var headers = Response.Headers;
        headers.ContentDisposition = "inline";
        if (file.Sensitivity == FileSensitivity.Public)
        {
            var seconds = Math.Max(0, (int)(expires - DateTime.UtcNow).TotalSeconds);
            headers.CacheControl = "public, max-age=" + seconds.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            headers.CacheControl = "private, no-store";
        }

        if (file.ContentType != FileInspector.Pdf)
        {
            headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        }

        return File(stream, file.ContentType);
    }

    private static AppException Invalid(string field, string code) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.",
            new Dictionary<string, string[]> { [field] = [code] });
}

/// <summary>Public base address of the API for file links: <c>Api:PublicBaseUrl</c> if set, else the current request's host.</summary>
internal sealed class HttpPublicBaseUrl(IHttpContextAccessor accessor, IConfiguration configuration) : IPublicBaseUrl
{
    public string BaseUrl =>
        configuration["Api:PublicBaseUrl"] is { Length: > 0 } configured
            ? configured
            : accessor.HttpContext is { } context ? $"{context.Request.Scheme}://{context.Request.Host}" : "";
}
