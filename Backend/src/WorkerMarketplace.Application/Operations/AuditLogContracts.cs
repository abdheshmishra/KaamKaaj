namespace WorkerMarketplace.Application.Operations;

// Audit log for staff with audit.view (API_PAYMENTS_ADMIN_SUPPORT §13, AD-14, step 10.1).

public sealed record AuditActor(Guid? UserPublicId, string? Name, string Role);

public sealed record AuditTarget(string Type, string Id);

public sealed record AuditLogItem(
    string AuditId,
    DateTime OccurredAtUtc,
    AuditActor Actor,
    string Action,
    AuditTarget Target,
    string? IpAddress,
    string? ReasonPreview);

public sealed record AuditLogPage(IReadOnlyList<AuditLogItem> Items, int Page, int PageSize, int TotalCount);

public sealed record AuditLogDetail(
    string AuditId,
    DateTime OccurredAtUtc,
    AuditActor Actor,
    string Action,
    AuditTarget Target,
    int? ReasonCodeId,
    string? ReasonText,
    string? Before,
    string? After,
    string? CorrelationId,
    string? IpAddress);

/// <summary>Non-personal filters (they may be in a URL). Dates are Kathmandu dates; both are required.</summary>
public sealed record AuditLogFilter(
    Guid? ActorId,
    string? Action,
    string? TargetType,
    string? TargetId,
    DateOnly? From,
    DateOnly? To);

/// <summary>POST body: an IP address or free text never goes in a URL.</summary>
public sealed record AuditLogSearch(string? IpAddress, string? Q, AuditLogFilter? Filters, int? Page, int? PageSize);
