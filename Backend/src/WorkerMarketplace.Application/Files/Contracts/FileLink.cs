namespace WorkerMarketplace.Application.Files;

/// <summary>Signed, read-only link to a file, valid until <c>ExpiresAtUtc</c>.</summary>
public sealed record FileLink(Guid FileId, string Url, DateTime ExpiresAtUtc);
