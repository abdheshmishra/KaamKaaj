using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations;

/// <summary>
/// Reads the audit log (§13, FR-ADM-007, step 10.1). The log is append-only: there is nothing to edit or delete.
/// Looking at it is itself logged (<c>audit.view</c>). Lists show a partly hidden IP; the detail shows it in full.
/// Phone numbers inside the before / after summaries are masked.
/// </summary>
public sealed partial class AuditLogQueries(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    public const int MaxDays = 92;
    private const int PreviewLength = 80;

    public Task<AuditLogPage> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken ct) =>
        FindAsync(filter, ipAddress: null, text: null, page, pageSize, "list", ct);

    public Task<AuditLogPage> SearchAsync(AuditLogSearch search, int page, int pageSize, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);
        return FindAsync(search.Filters ?? new AuditLogFilter(null, null, null, null, null, null),
            Clean(search.IpAddress, 45), Clean(search.Q, 100), page, pageSize, "search", ct);
    }

    public async Task<AuditLogDetail> DetailAsync(long id, CancellationToken ct)
    {
        var row = await (from entry in db.Set<AuditLog>().AsNoTracking()
                         join actor in db.Set<User>() on entry.ActorUserId equals actor.Id into actors
                         from actor in actors.DefaultIfEmpty()
                         where entry.Id == id
                         select new { entry, ActorPublicId = (Guid?)actor.PublicId, ActorName = actor.FullName })
                      .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                  ?? throw AppException.NotFound();
        await RecordViewAsync("entry", id.ToString(System.Globalization.CultureInfo.InvariantCulture), null, ct)
            .ConfigureAwait(false);
        var e = row.entry;
        return new AuditLogDetail(e.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), Utc(e.OccurredAt),
            new AuditActor(row.ActorPublicId, row.ActorName, e.ActorRole), e.Action, new AuditTarget(e.EntityType, e.EntityId),
            e.ReasonCodeId, e.Note, MaskPhones(e.BeforeJson), MaskPhones(e.AfterJson), e.CorrelationId, e.IpAddress);
    }

    private async Task<AuditLogPage> FindAsync(AuditLogFilter filter, string? ipAddress, string? text, int page,
        int pageSize, string how, CancellationToken ct)
    {
        if (filter.From is not { } from || filter.To is not { } to || to < from || to.DayNumber - from.DayNumber >= MaxDays)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.DateRangeInvalid,
                $"Choose a from and to date, at most {MaxDays} days apart.");
        }

        var start = NepalCalendar.StartOfDayUtc(from);
        var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
        var query = from entry in db.Set<AuditLog>().AsNoTracking()
                    join actor in db.Set<User>() on entry.ActorUserId equals actor.Id into actors
                    from actor in actors.DefaultIfEmpty()
                    where entry.OccurredAt >= start && entry.OccurredAt < end
                    select new { entry, ActorPublicId = (Guid?)actor.PublicId, ActorName = actor.FullName };
        if (filter.ActorId is { } actorId)
        {
            query = query.Where(r => r.ActorPublicId == actorId);
        }

        if (Clean(filter.Action, 100) is { } action)
        {
            query = query.Where(r => r.entry.Action == action);
        }

        if (Clean(filter.TargetType, 100) is { } targetType)
        {
            query = query.Where(r => r.entry.EntityType == targetType);
        }

        if (Clean(filter.TargetId, 100) is { } targetId)
        {
            query = query.Where(r => r.entry.EntityId == targetId);
        }

        if (ipAddress is not null)
        {
            query = query.Where(r => r.entry.IpAddress == ipAddress);
        }

        if (text is not null)
        {
            query = query.Where(r => r.entry.Action.Contains(text) || r.entry.EntityId.Contains(text)
                                     || (r.entry.Note != null && r.entry.Note.Contains(text))
                                     || (r.ActorName != null && r.ActorName.Contains(text)));
        }

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.OrderByDescending(r => r.entry.OccurredAt).ThenByDescending(r => r.entry.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct).ConfigureAwait(false);
        await RecordViewAsync(how, "all", new
        {
            from, to, filter.Action, filter.TargetType, filter.TargetId, byActor = filter.ActorId is not null,
            byIp = ipAddress is not null, byText = text is not null,
        }, ct).ConfigureAwait(false);
        var items = rows.Select(r => new AuditLogItem(
            r.entry.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), Utc(r.entry.OccurredAt),
            new AuditActor(r.ActorPublicId, r.ActorName, r.entry.ActorRole), r.entry.Action,
            new AuditTarget(r.entry.EntityType, r.entry.EntityId), MaskIp(r.entry.IpAddress), Preview(r.entry.Note))).ToList();
        return new AuditLogPage(items, page, pageSize, total);
    }

    /// <summary>Viewing the log is logged too (AD-14). The search words and IP themselves are not stored.</summary>
    private Task RecordViewAsync(string how, string entityId, object? after, CancellationToken ct) =>
        audit.RecordNowAsync("audit.view", how == "entry" ? nameof(AuditLog) : "AuditLog." + how, entityId,
            currentUser.UserId, currentUser.Role ?? "Admin", after, ct);

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string? Clean(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var t && t.Length > max ? t[..max] : value.Trim();

    private static string? Preview(string? note) =>
        note is null ? null : note.Length <= PreviewLength ? note : note[..PreviewLength].TrimEnd() + "…";

    /// <summary>103.10.45.12 → 103.10.x.x; for IPv6 only the first two groups are kept.</summary>
    internal static string? MaskIp(string? ip)
    {
        if (string.IsNullOrEmpty(ip))
        {
            return null;
        }

        if (ip.Contains(':', StringComparison.Ordinal))
        {
            var groups = ip.Split(':');
            return groups.Length > 2 ? $"{groups[0]}:{groups[1]}:x" : "x";
        }

        var parts = ip.Split('.');
        return parts.Length == 4 ? $"{parts[0]}.{parts[1]}.x.x" : "x";
    }

    /// <summary>Any Nepal mobile number in a summary shows only its last three digits.</summary>
    internal static string? MaskPhones(string? json) =>
        json is null ? null : PhonePattern().Replace(json, m => "98XX-XXX-" + m.Value[^3..]);

    [GeneratedRegex(@"(\+?977)?9[78]\d{8}")]
    private static partial Regex PhonePattern();

}
