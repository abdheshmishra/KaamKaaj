using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// The support agent's side (API §16, step 10.3, D-117). An agent only ever sees cases assigned to them — anything
/// else is "not found" (D-018). They gather information and recommend; they never resolve, refund, cancel, complete
/// or restrict (FR-DSP-006). The booking view leaves out phone numbers, the full address, documents and the parties'
/// other bookings.
/// </summary>
public sealed class SupportCaseService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    AuditTrail audit,
    CaseCore core)
{
    /// <summary>GET /support/cases.</summary>
    public async Task<SupportCaseList> ListAsync(SupportCaseFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var me = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        var atRisk = now + CaseCore.AtRiskWindow;
        var query = db.Set<SupportCase>().AsNoTracking().Where(c => c.AssignedToUserId == me);
        query = filter.Tab switch
        {
            "needs-response" => query.Where(c => c.Status == CaseStatus.Open || c.Status == CaseStatus.UnderReview),
            "awaiting-information" => query.Where(c => c.Status == CaseStatus.AwaitingInformation),
            "recommended" => query.Where(c => CaseCore.OpenStatuses.Contains(c.Status)
                                              && db.Set<CaseRecommendation>().Any(r => r.CaseId == c.Id && r.AgentUserId == me)),
            "closed" => query.Where(c => !CaseCore.OpenStatuses.Contains(c.Status)),
            _ => query,
        };

        var types = filter.Type.Select(t => Enum.Parse<CaseType>(t, true)).ToList();
        if (types.Count > 0)
        {
            query = query.Where(c => types.Contains(c.Type));
        }

        var open = CaseCore.OpenStatuses;
        query = filter.Sla switch
        {
            "Overdue" => query.Where(c => open.Contains(c.Status)
                                          && ((c.FirstRespondedAt == null && c.FirstResponseDueAt < now) || c.ResolutionDueAt < now)),
            "AtRisk" => query.Where(c => open.Contains(c.Status)
                                         && !((c.FirstRespondedAt == null && c.FirstResponseDueAt < now) || c.ResolutionDueAt < now)
                                         && ((c.FirstRespondedAt == null && c.FirstResponseDueAt < atRisk) || c.ResolutionDueAt < atRisk)),
            "OnTime" => query.Where(c => !open.Contains(c.Status)
                                         || !((c.FirstRespondedAt == null && c.FirstResponseDueAt < atRisk) || c.ResolutionDueAt < atRisk)),
            _ => query,
        };

        if (filter.From is { } from)
        {
            var start = NepalCalendar.StartOfDayUtc(from);
            query = query.Where(c => c.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
            query = query.Where(c => c.CreatedAt < end);
        }

        query = filter.Sort switch
        {
            "firstResponseDueAtUtc:desc" => query.OrderByDescending(c => c.FirstResponseDueAt).ThenByDescending(c => c.Id),
            "resolutionDueAtUtc:asc" => query.OrderBy(c => c.ResolutionDueAt).ThenBy(c => c.Id),
            "resolutionDueAtUtc:desc" => query.OrderByDescending(c => c.ResolutionDueAt).ThenByDescending(c => c.Id),
            "createdAtUtc:asc" => query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            "createdAtUtc:desc" => query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
            _ => query.OrderBy(c => c.FirstResponseDueAt).ThenBy(c => c.Id),
        };

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct)
            .ConfigureAwait(false);
        var bookingIds = rows.Where(c => c.BookingId != null).Select(c => c.BookingId!.Value).ToList();
        var numbers = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.BookingNumber, ct).ConfigureAwait(false);
        var raiserIds = rows.Where(c => c.RaisedByUserId != null).Select(c => c.RaisedByUserId!.Value).ToList();
        var raisers = await db.Set<User>().AsNoTracking().Where(u => raiserIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct).ConfigureAwait(false);
        var caseIds = rows.Select(c => c.Id).ToList();
        var lastMessages = await db.Set<CaseMessage>().AsNoTracking().Where(m => caseIds.Contains(m.CaseId))
            .GroupBy(m => m.CaseId).Select(g => new { g.Key, Last = g.Max(m => m.CreatedAt) })
            .ToDictionaryAsync(x => x.Key, x => x.Last, ct).ConfigureAwait(false);

        var items = rows.Select(c =>
        {
            var updated = c.UpdatedAt ?? c.CreatedAt;
            if (lastMessages.TryGetValue(c.Id, out var last) && last > updated)
            {
                updated = last;
            }

            return new SupportCaseItem(c.PublicId, c.CaseNumber, c.Type.ToString(),
                c.BookingId is { } b ? numbers[b] : null,
                new CaseRaisedBy(c.RaisedByUserId is null ? ActorRoles.System
                        : c.RaisedByRole == ActorRoles.Customer ? ActorRoles.Customer : ActorRoles.Provider,
                    c.RaisedByUserId is { } r ? AdminPeople.FirstPart(raisers.GetValueOrDefault(r)) : null),
                c.Status.ToString(), c.FirstResponseDueAt, c.ResolutionDueAt, CaseCore.SlaStatus(c, now), updated);
        }).ToList();
        return new SupportCaseList(items, filter.Page, filter.PageSize, total);
    }

    /// <summary>GET /support/cases/{id}: the case and, with bookings.view-limited, the limited booking view. Audited.</summary>
    public async Task<SupportCaseDetail> DetailAsync(Guid caseId, bool limitedBookingView, CancellationToken ct)
    {
        var me = currentUser.RequireUserId();
        var c = await core.FindAsync(caseId, me, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var activity = await core.ActivityAsync(c, ct).ConfigureAwait(false);
        var (description, evidence) = CaseCore.DescriptionOf(c, activity);
        Booking? booking = null;
        SupportBookingView? view = null;
        if (c.BookingId is { } bookingId)
        {
            booking = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
            if (limitedBookingView)
            {
                view = await BookingViewAsync(booking, ct).ConfigureAwait(false);
            }
        }

        List<string> actions = [];
        if (CaseCore.IsOpen(c))
        {
            actions.AddRange(["addNote", "requestInfo"]);
            if (CaseCore.ResolvableTypes.Contains(c.Type) && booking is not null)
            {
                actions.Add("recommend");
            }

            if (c.EscalatedAt is null)
            {
                actions.Add("escalate");
            }
        }

        await audit.RecordNowAsync("case.view", nameof(SupportCase), c.PublicId.ToString(), me, currentUser.StaffRole(),
            new { type = c.Type.ToString() }, ct).ConfigureAwait(false);
        return new SupportCaseDetail(c.PublicId, c.CaseNumber, c.Type.ToString(), c.Status.ToString(),
            await core.CategoryAsync(c, ct).ConfigureAwait(false), description, evidence, CaseCore.Sla(c, now),
            booking?.HasOpenDispute ?? false, view, activity,
            booking is not null && c.Type is CaseType.Dispute or CaseType.Complaint, c.EscalatedAt, actions);
    }

    /// <summary>SP-02's field list only.</summary>
    private async Task<SupportBookingView> BookingViewAsync(Booking booking, CancellationToken ct)
    {
        var service = await db.Set<Service>().AsNoTracking().Where(s => s.Id == booking.ServiceId).Select(s => s.NameEn)
            .FirstAsync(ct).ConfigureAwait(false);
        var area = await (from w in db.Set<Ward>().AsNoTracking()
                          join m in db.Set<Municipality>().AsNoTracking() on w.MunicipalityId equals m.Id
                          where w.Id == booking.WardId
                          select new { m.NameEn, w.WardNo }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var customer = await db.Set<User>().AsNoTracking().Where(u => u.Id == booking.CustomerUserId).Select(u => u.FullName)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
            .Select(p => new { p.DisplayName, p.Type }).FirstAsync(ct).ConfigureAwait(false);
        var member = await (from a in db.Set<BookingAssignment>().AsNoTracking()
                            join u in db.Set<User>().AsNoTracking() on a.MemberUserId equals u.Id
                            where a.BookingId == booking.Id
                            orderby a.Id descending
                            select u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var timeline = await db.Set<BookingStatusChange>().AsNoTracking().Where(h => h.BookingId == booking.Id)
            .OrderBy(h => h.OccurredAt).ThenBy(h => h.Id)
            .Select(h => new SupportTimelineItem(h.ToStatus.ToString(), h.OccurredAt, h.ActorRole)).ToListAsync(ct)
            .ConfigureAwait(false);
        var quotes = await (from q in db.Set<Quote>().AsNoTracking()
                            join v in db.Set<QuoteVersion>().AsNoTracking() on q.Id equals v.QuoteId
                            where q.BookingId == booking.Id
                            orderby q.Id, v.VersionNo
                            select new { v.VersionNo, v.Total, v.Status, v.SubmittedAt }).ToListAsync(ct).ConfigureAwait(false);
        var payment = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.BookingId == booking.Id && p.Purpose == PaymentPurpose.BookingPayment)
            .OrderByDescending(p => p.Id).Select(p => new SupportPaymentView(p.Method.ToString(), p.Status.ToString(), p.Amount))
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return new SupportBookingView(service, booking.Status.ToString(), booking.SlotStart,
            area is null ? null : $"{area.NameEn}, Ward {area.WardNo}", AdminBookingService.ShortName(customer),
            new SupportProviderView(provider.Type == ProviderType.Individual
                ? AdminBookingService.ShortName(provider.DisplayName) ?? provider.DisplayName : provider.DisplayName,
                provider.Type.ToString()),
            AdminPeople.FirstPart(member), timeline,
            quotes.Select(q => new SupportQuoteView(q.VersionNo, q.Total, q.Status == QuoteVersionStatus.Approved, q.SubmittedAt))
                .ToList(),
            payment, booking.WorkSubmittedAt);
    }

    /// <summary>GET /support/cases/{id}/chat.</summary>
    public async Task<CaseChat> ChatAsync(Guid caseId, string? cursor, int? limit, CancellationToken ct) =>
        await core.ChatAsync(await core.FindAsync(caseId, currentUser.RequireUserId(), ct).ConfigureAwait(false),
            cursor, limit, ct).ConfigureAwait(false);

    /// <summary>POST /support/cases/{id}/notes: not on a closed case.</summary>
    public async Task<CaseNoteAdded> AddNoteAsync(Guid caseId, CaseNoteRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var c = await core.FindAsync(caseId, currentUser.RequireUserId(), ct).ConfigureAwait(false);
        if (!CaseCore.IsOpen(c))
        {
            throw CaseCore.Closed();
        }

        return await core.AddNoteAsync(c, input.Body!, ct).ConfigureAwait(false);
    }

    /// <summary>POST /support/cases/{id}/request-info.</summary>
    public async Task<CaseInfoRequested> RequestInfoAsync(Guid caseId, CaseInfoRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var c = await core.FindAsync(caseId, currentUser.RequireUserId(), ct).ConfigureAwait(false);
        return await core.RequestInfoAsync(c, input, true, ct).ConfigureAwait(false);
    }

    /// <summary>POST /support/cases/{id}/recommend: same rules as resolving; nothing changes on the booking.</summary>
    public async Task<CaseRecommended> RecommendAsync(Guid caseId, CaseRecommendRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var me = currentUser.RequireUserId();
        var c = await core.FindAsync(caseId, me, ct).ConfigureAwait(false);
        if (!CaseCore.ResolvableTypes.Contains(c.Type) || c.BookingId is not { } bookingId)
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.WrongCaseType,
                "Recommendations are for disputes, complaints and no-shows about a booking.");
        }

        if (!CaseCore.IsOpen(c))
        {
            throw CaseCore.Closed();
        }

        var booking = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
        var money = await core.MoneyAsync(booking, ct).ConfigureAwait(false);
        var outcomes = CaseCore.CheckOutcomes(input.Outcomes, money);
        var stored = outcomes.Select(o => new CaseOutcomeInput(o.Type.ToString(), o.Amount, o.Fault?.ToString(), o.Details))
            .ToList();
        var json = System.Text.Json.JsonSerializer.Serialize(stored, CaseCore.JsonOptions);
        if (json.Length > 1000)
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.OutcomesInvalid, "The outcome details are too long.")
                .WithDetail("field", "outcomes");
        }

        var row = new CaseRecommendation
        {
            CaseId = c.Id,
            AgentUserId = me,
            RecommendedOutcomesJson = json,
            Note = input.Reasoning!.Trim(),
        };
        db.Set<CaseRecommendation>().Add(row);
        audit.Add("case.recommend", nameof(SupportCase), c.PublicId.ToString(), me, currentUser.StaffRole(),
            after: new { outcomes = stored.Select(o => o.Outcome) });
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return new CaseRecommended(row.CreatedAt);
    }

    /// <summary>POST /support/cases/{id}/escalate: marks the case for admins; it stays with the agent.</summary>
    public async Task<CaseEscalated> EscalateAsync(Guid caseId, CaseEscalateRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var me = currentUser.RequireUserId();
        var found = await core.FindAsync(caseId, me, ct).ConfigureAwait(false);
        var reason = await AdminPeople.ReasonAsync(db, ReasonLists.SupportEscalation, input.Reason!.Code, ct)
            .ConfigureAwait(false);
        SupportCase? supportCase = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            if (!CaseCore.IsOpen(supportCase))
            {
                throw CaseCore.Closed();
            }

            if (supportCase.EscalatedAt is not null)
            {
                throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This case is already escalated.");
            }

            supportCase.EscalatedAt = clock.UtcNow.UtcDateTime;
            var text = input.Reason.Text!.Trim();
            db.Set<CaseMessage>().Add(new CaseMessage
            {
                CaseId = supportCase.Id, AuthorUserId = me, Visibility = CaseMessageVisibility.Internal,
                Body = $"Escalated ({reason.LabelEn}): {text}",
            });
            audit.Add("case.escalate", nameof(SupportCase), supportCase.PublicId.ToString(), me, currentUser.StaffRole(),
                after: new { reason = reason.Code }, note: text);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new CaseEscalated(true, supportCase!.EscalatedAt!.Value);
    }
}
