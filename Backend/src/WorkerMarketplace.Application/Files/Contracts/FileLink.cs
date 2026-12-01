namespace WorkerMarketplace.Application.Files.Contracts;

/// <summary>Signed, read-only link to a file, valid until <c>ExpiresAtUtc</c>.</summary>
public sealed record FileLink(Guid FileId, string Url, DateTime ExpiresAtUtc);
