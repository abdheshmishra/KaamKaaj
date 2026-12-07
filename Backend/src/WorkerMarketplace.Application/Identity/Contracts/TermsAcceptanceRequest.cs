namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Body of POST /me/terms-acceptances.</summary>
public sealed record TermsAcceptanceRequest(IReadOnlyList<AcceptedDocument>? Acceptances, bool? AgeConfirmed18);

/// <summary>One document the user agreed to: <c>Terms</c> or <c>Privacy</c>, and the version they read.</summary>
public sealed record AcceptedDocument(string? DocumentType, string? DocumentVersion);
