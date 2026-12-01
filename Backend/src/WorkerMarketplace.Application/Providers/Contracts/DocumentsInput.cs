namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The identity documents step: front, back and a selfie.</summary>
public sealed record DocumentsInput(string? IdDocumentKind, Guid? FrontUploadId, Guid? BackUploadId,
    Guid? SelfieUploadId, string? DocumentNumber, short? IssueDistrictId, bool? ConsentGiven);
