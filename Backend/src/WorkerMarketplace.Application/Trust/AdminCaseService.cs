using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// The admin side of cases (API §9, step 10.3, D-117): the queue and search, a case with its activity and
/// recommendations, the booking evidence and chat, notes, asking for information, review, reject, close and
/// assigning to support agents. Resolving with outcomes is <see cref="DisputeResolutionService"/>.
/// </summary>
public sealed class AdminCaseService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    AuditTrail audit,
    CaseCore core,
    IBookingCalendar calendar,
    BookingWorkService work,
    BookingHistory history)
{
    public const int MaxBulk = 50;

    // ---------- queue ----------

    /// <summary>GET /admin/cases.</summary>
    public async Task<AdminCaseList> ListAsync(AdminCaseFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var now = clock.UtcNow.UtcDateTime;
        var atRisk = now + CaseCore.AtRiskWindow;
        var query = db.Set<SupportCase>().AsNoTracking();
        query = filter.Tab switch
        {
            "unassigned" => query.Where(c => CaseCore.OpenStatuses.Contains(c.Status) && c.AssignedToUserId == null),
            "open" => query.Where(c => CaseCore.OpenStatuses.Contains(c.Status)),
            "escalated" => query.Where(c => CaseCore.OpenStatuses.Contains(c.Status) && c.EscalatedAt != null),
            "resolved" => query.Where(c => c.Status == CaseStatus.Resolved),
            "rejected" => query.Where(c => c.Status == CaseStatus.Rejected),
            _ => query,
        };

        var types = filter.Type.Select(t => Enum.Parse<CaseType>(t, true)).ToList();
        if (types.Count > 0)
        {
            query = query.Where(c => types.Contains(c.Type));
        }

        var statuses = filter.Status.Select(s => Enum.Parse<CaseStatus>(s, true)).ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(c => statuses.Contains(c.Status));
        }

        if (!string.IsNullOrEmpty(filter.CategoryCode))
        {
            var code = filter.CategoryCode;
            query = query.Where(c => db.Set<ReasonCode>().Any(r => r.Id == c.CategoryReasonCodeId && r.Code == code));
        }

        query = filter.RaisedBy switch
        {
            "Customer" => query.Where(c => c.RaisedByRole == ActorRoles.Customer),
            "Provider" => query.Where(c => c.RaisedByUserId != null && c.RaisedByRole != ActorRoles.Customer),
            "System" => query.Where(c => c.RaisedByUserId == null),
            _ => query,
        };

        if (filter.Assignee == "none")
        {
            query = query.Where(c => c.AssignedToUserId == null);
        }
        else if (Guid.TryParse(filter.Assignee, out var agent))
        {
            query = query.Where(c => db.Set<User>().Any(u => u.Id == c.AssignedToUserId && u.PublicId == agent));
        }

        if (filter.SlaAtRisk == true)
        {
            query = query.Where(c => CaseCore.OpenStatuses.Contains(c.Status)
                                     && ((c.FirstRespondedAt == null && c.FirstResponseDueAt < atRisk) || c.ResolutionDueAt < atRisk));
        }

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
            "resolutionDueAtUtc:desc" => query.OrderByDescending(c => c.ResolutionDueAt).ThenByDescending(c => c.Id),
            "firstResponseDueAtUtc:asc" => query.OrderBy(c => c.FirstResponseDueAt).ThenBy(c => c.Id),
            "firstResponseDueAtUtc:desc" => query.OrderByDescending(c => c.FirstResponseDueAt).ThenByDescending(c => c.Id),
            "createdAtUtc:asc" => query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            "createdAtUtc:desc" => query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
            _ => query.OrderBy(c => c.ResolutionDueAt).ThenBy(c => c.Id),
        };
        return await PageAsync(query, filter.Page, filter.PageSize, ct).ConfigureAwait(false);
    }

    /// <summary>POST /admin/cases/search: case number, booking number, or a party's name.</summary>
    public async Task<AdminCaseList> SearchAsync(CaseSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var q = request.Q!.Trim();
        var query = db.Set<SupportCase>().AsNoTracking().Where(c =>
            c.CaseNumber.Contains(q)
            || db.Set<Booking>().Any(b => b.Id == c.BookingId
                                          && (b.BookingNumber.Contains(q)
                                              || db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.DisplayName.Contains(q))
                                              || db.Set<User>().Any(u => u.Id == b.CustomerUserId && u.FullName!.Contains(q))))
            || db.Set<User>().Any(u => u.Id == c.RaisedByUserId && u.FullName!.Contains(q)));
        var types = (request.Filters?.Type ?? []).Select(t => Enum.Parse<CaseType>(t, true)).ToList();
        if (types.Count > 0)
        {
            query = query.Where(c => types.Contains(c.Type));
        }

        return await PageAsync(query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
            request.Page ?? 1, request.PageSize ?? 20, ct).ConfigureAwait(false);
    }

    private async Task<AdminCaseList> PageAsync(IQueryable<SupportCase> query, int page, int size, CancellationToken ct)
    {
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.Skip((page - 1) * size).Take(size).ToListAsync(ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var bookingIds = rows.Where(c => c.BookingId != null).Select(c => c.BookingId!.Value).Distinct().ToList();
        var bookings = await (from b in db.Set<Booking>().AsNoTracking()
                              join p in db.Set<Provider>().AsNoTracking() on b.ProviderId equals p.Id
                              join u in db.Set<User>().AsNoTracking() on b.CustomerUserId equals u.Id
                              where bookingIds.Contains(b.Id)
                              select new { b.Id, b.BookingNumber, b.HasOpenDispute, Customer = u.FullName, p.DisplayName, p.Type })
            .ToDictionaryAsync(b => b.Id, ct).ConfigureAwait(false);
        var peopleIds = rows.SelectMany(c => new[] { c.RaisedByUserId, c.AssignedToUserId }).Where(i => i != null)
            .Select(i => i!.Value).Distinct().ToList();
        var people = await db.Set<User>().AsNoTracking().Where(u => peopleIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.PublicId, u.FullName }, ct).ConfigureAwait(false);
        var caseIds = rows.Select(c => c.Id).ToList();
        var recommendations = (await db.Set<CaseRecommendation>().AsNoTracking().Where(r => caseIds.Contains(r.CaseId))
                .OrderBy(r => r.Id).ToListAsync(ct).ConfigureAwait(false))
            .GroupBy(r => r.CaseId).ToDictionary(g => g.Key, g => g.Last().RecommendedOutcomesJson);

        var items = rows.Select(c =>
        {
            var booking = c.BookingId is { } b ? bookings[b] : null;
            var raiser = c.RaisedByUserId is { } r && people.TryGetValue(r, out var raisedBy) ? raisedBy.FullName : null;
            var agent = c.AssignedToUserId is { } a && people.TryGetValue(a, out var assigned)
                ? new CaseAgent(assigned.PublicId, assigned.FullName ?? "")
                : null;
            IReadOnlyList<string> parties = booking is null
                ? raiser is null ? [] : [AdminBookingService.ShortName(raiser) ?? ""]
                : [AdminBookingService.ShortName(booking.Customer) ?? "",
                    booking.Type == ProviderType.Individual ? AdminBookingService.ShortName(booking.DisplayName) ?? "" : booking.DisplayName];
            return new AdminCaseItem(c.PublicId, c.CaseNumber, c.Type.ToString(), booking?.BookingNumber,
                new CaseRaisedBy(c.RaisedByUserId is null ? ActorRoles.System : RoleOf(c), AdminPeople.FirstPart(raiser)),
                parties, c.Status.ToString(), agent,
                recommendations.TryGetValue(c.Id, out var json) ? FirstOutcome(json) : null,
                c.EscalatedAt != null, c.FirstResponseDueAt, c.FirstRespondedAt, c.ResolutionDueAt,
                CaseCore.Overdue(c, now), booking?.HasOpenDispute ?? false);
        }).ToList();
        return new AdminCaseList(items, page, size, total);
    }

    private static string RoleOf(SupportCase c) =>
        c.RaisedByRole == ActorRoles.Customer ? ActorRoles.Customer : ActorRoles.Provider;

    private static string? FirstOutcome(string json) =>
        System.Text.Json.JsonSerializer.Deserialize<List<CaseOutcomeInput>>(json, CaseCore.JsonOptions)?.FirstOrDefault()?.Outcome;

    // ---------- one case ----------

    /// <summary>GET /admin/cases/{id}: summary, activity with internal notes, recommendations, money. Audited.</summary>
    public async Task<AdminCaseDetail> DetailAsync(Guid caseId, bool canResolve, bool canAssign, CancellationToken ct)
    {
        var c = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var activity = await core.ActivityAsync(c, ct).ConfigureAwait(false);
        var (description, evidence) = CaseCore.DescriptionOf(c, activity);
        var booking = c.BookingId is { } bookingId
            ? await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false)
            : null;
        var raiser = c.RaisedByUserId is { } raiserId
            ? await db.Set<User>().AsNoTracking().Where(u => u.Id == raiserId).Select(u => u.FullName).FirstOrDefaultAsync(ct)
                .ConfigureAwait(false)
            : null;
        var recommendations = await RecommendationsAsync(c.Id, ct).ConfigureAwait(false);
        var money = booking is not null && CaseCore.ResolvableTypes.Contains(c.Type)
            ? await core.MoneyAsync(booking, ct).ConfigureAwait(false)
            : null;

        List<string> actions = [];
        if (CaseCore.IsOpen(c))
        {
            actions.Add("addNote");
            if (canResolve)
            {
                actions.Add("requestInfo");
                if (c.Status != CaseStatus.UnderReview)
                {
                    actions.Add("startReview");
                }

                actions.Add("reject");
                actions.Add(CaseCore.ResolvableTypes.Contains(c.Type) && booking is not null ? "resolve" : "close");
            }

            if (canAssign)
            {
                actions.Add("assign");
            }
        }

        if (booking is not null && c.Type is CaseType.Dispute or CaseType.Complaint)
        {
            actions.Add("readChat");
        }

        await audit.RecordNowAsync("case.view", nameof(SupportCase), c.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), new { type = c.Type.ToString() }, ct).ConfigureAwait(false);
        return new AdminCaseDetail(c.PublicId, c.CaseNumber, c.Type.ToString(), c.Status.ToString(),
            await core.CategoryAsync(c, ct).ConfigureAwait(false), description, booking?.BookingNumber, booking?.PublicId,
            booking?.Status.ToString(),
            new CaseRaisedByDetail(c.RaisedByUserId is null ? ActorRoles.System : RoleOf(c), raiser, c.CreatedAt),
            await core.AgentAsync(c.AssignedToUserId, ct).ConfigureAwait(false), CaseCore.Sla(c, now),
            booking?.HasOpenDispute ?? false, evidence, activity, recommendations, c.EscalatedAt,
            c.Status == CaseStatus.AwaitingInformation ? c.InfoRequestDueAt : null, c.ResolvedAt,
            money is null ? null : CaseCore.PaymentView(money), actions, Concurrency.ETag(c.RowVersion));
    }

    internal async Task<IReadOnlyList<CaseRecommendationView>> RecommendationsAsync(long caseId, CancellationToken ct)
    {
        var rows = await (from r in db.Set<CaseRecommendation>().AsNoTracking()
                          join u in db.Set<User>().AsNoTracking() on r.AgentUserId equals u.Id
                          where r.CaseId == caseId
                          orderby r.Id
                          select new { u.FullName, r.RecommendedOutcomesJson, r.Note, r.CreatedAt }).ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(r => new CaseRecommendationView(r.FullName ?? "",
            System.Text.Json.JsonSerializer.Deserialize<List<CaseOutcomeInput>>(r.RecommendedOutcomesJson, CaseCore.JsonOptions) ?? [],
            r.Note, r.CreatedAt)).ToList();
    }

    /// <summary>GET /admin/cases/{id}/evidence: the booking's record, read-only. Audited.</summary>
    public async Task<CaseEvidence> EvidenceAsync(Guid caseId, CancellationToken ct)
    {
        var c = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        if (c.BookingId is not { } bookingId)
        {
            throw AppException.NotFound();
        }

        var booking = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
        var refundRows = await db.Set<Refund>().AsNoTracking().Where(r => r.BookingId == bookingId).OrderBy(r => r.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var photos = await (from f in db.Set<BookingFile>().AsNoTracking()
                            join s in db.Set<StoredFile>().AsNoTracking() on f.FileId equals s.Id
                            where f.BookingId == bookingId
                            orderby f.Id
                            select new CasePhotoRef(s.PublicId, f.Kind.ToString())).ToListAsync(ct).ConfigureAwait(false);
        var evidence = new CaseEvidence(
            await AdminBookingService.TimelineAsync(db, bookingId, ct).ConfigureAwait(false),
            await AdminBookingService.QuotesAsync(db, bookingId, ct).ConfigureAwait(false),
            await AdminBookingService.PaymentsAsync(db, bookingId, ct).ConfigureAwait(false),
            refundRows.Select(r => new CaseRefundView(r.PublicId, r.Amount, r.FaultParty.ToString(), r.Method.ToString(),
                r.Status.ToString(), r.CreatedAt)).ToList(),
            await AdminBookingService.CancellationAsync(db, booking, ct).ConfigureAwait(false),
            photos);
        await audit.RecordNowAsync("case.evidence.view", nameof(SupportCase), c.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(), new { booking = booking.BookingNumber }, ct).ConfigureAwait(false);
        return evidence;
    }

    /// <summary>GET /admin/cases/{id}/chat.</summary>
    public async Task<CaseChat> ChatAsync(Guid caseId, string? cursor, int? limit, CancellationToken ct) =>
        await core.ChatAsync(await core.FindAsync(caseId, null, ct).ConfigureAwait(false), cursor, limit, ct)
            .ConfigureAwait(false);

    // ---------- actions ----------

    /// <summary>POST /admin/cases/{id}/notes.</summary>
    public async Task<CaseNoteAdded> AddNoteAsync(Guid caseId, CaseNoteRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return await core.AddNoteAsync(await core.FindAsync(caseId, null, ct).ConfigureAwait(false), input.Body!, ct)
            .ConfigureAwait(false);
    }

    /// <summary>POST /admin/cases/{id}/request-info.</summary>
    public async Task<CaseInfoRequested> RequestInfoAsync(Guid caseId, CaseInfoRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return await core.RequestInfoAsync(await core.FindAsync(caseId, null, ct).ConfigureAwait(false), input, false, ct)
            .ConfigureAwait(false);
    }

    /// <summary>POST /admin/cases/{id}/start-review: Open or AwaitingInformation → UnderReview.</summary>
    public async Task<CaseStatusAnswer> StartReviewAsync(Guid caseId, CancellationToken ct)
    {
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        SupportCase? supportCase = null;
        await InTransactionAsync(async token =>
        {
            supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            if (supportCase.Status is not (CaseStatus.Open or CaseStatus.AwaitingInformation))
            {
                throw CaseCore.StateError(supportCase, "Only an open or waiting case can be taken for review.");
            }

            var before = supportCase.Status;
            supportCase.Status = CaseStatus.UnderReview;
            supportCase.InfoRequestDueAt = null;
            supportCase.FirstRespondedAt ??= clock.UtcNow.UtcDateTime;
            core.Announce(supportCase, "start-review");
            audit.Add("case.start-review", nameof(SupportCase), supportCase.PublicId.ToString(), currentUser.UserId,
                currentUser.StaffRole(), before: new { status = before.ToString() },
                after: new { status = supportCase.Status.ToString() });
        }, ct).ConfigureAwait(false);
        return new CaseStatusAnswer(supportCase!.Status.ToString());
    }

    /// <summary>
    /// POST /admin/cases/{id}/reject. A disputed booking ends Completed (manual): if the dispute came at hand-in the
    /// completion steps run now (amount due, commission, L-1); otherwise it simply goes back to Completed. Either way the
    /// payment pause ends. The reason is shown to both parties.
    /// </summary>
    public async Task<CaseRejected> RejectAsync(Guid caseId, string? ifMatch, CaseRejectRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        var providerId = await ProviderOfAsync(found, ct).ConfigureAwait(false);
        SupportCase? supportCase = null;
        Booking? booking = null;
        await InTransactionAsync(async token =>
        {
            if (providerId is { } lockId)
            {
                await calendar.LockProviderAsync(lockId, token).ConfigureAwait(false);
            }

            supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(supportCase.RowVersion));
            if (!CaseCore.IsOpen(supportCase))
            {
                throw CaseCore.StateError(supportCase, "This case is already closed.");
            }

            var now = clock.UtcNow.UtcDateTime;
            var staffId = currentUser.RequireUserId();
            var reason = input.Reason!.Text!.Trim();
            booking = await EndDisputeAsync(supportCase, staffId, reason, now, token).ConfigureAwait(false);
            supportCase.Status = CaseStatus.Rejected;
            supportCase.ResolvedAt = now;
            supportCase.InfoRequestDueAt = null;
            supportCase.FirstRespondedAt ??= now;
            db.Set<CaseMessage>().Add(new CaseMessage
            {
                CaseId = supportCase.Id, AuthorUserId = staffId, Visibility = CaseMessageVisibility.Parties, Body = reason,
            });
            core.Announce(supportCase, "reject");
            audit.Add("case.reject", nameof(SupportCase), supportCase.PublicId.ToString(), staffId, currentUser.StaffRole(),
                after: new { status = supportCase.Status.ToString(), bookingStatus = booking?.Status.ToString() }, note: reason);
        }, ct).ConfigureAwait(false);
        return new CaseRejected(supportCase!.Status.ToString(), booking?.Status.ToString(),
            booking?.CompletionMethod?.ToString(), booking?.HasOpenDispute ?? false);
    }

    /// <summary>
    /// A dispute case closing without outcomes: its Disputed booking ends Completed (FR-DSP-013) and the pause ends.
    /// Returns the booking (tracked), or null when the case has none.
    /// </summary>
    internal async Task<Booking?> EndDisputeAsync(SupportCase supportCase, long staffId, string note, DateTime now,
        CancellationToken ct)
    {
        if (supportCase.BookingId is not { } bookingId)
        {
            return null;
        }

        var booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
        await db.Entry(booking).ReloadAsync(ct).ConfigureAwait(false);
        if (supportCase.Type != CaseType.Dispute || booking.Status != BookingStatus.Disputed)
        {
            return booking;
        }

        var from = booking.Status;
        if (booking.CompletedAt is null)
        {
            await work.CompleteByStaffAsync(booking, staffId, currentUser.StaffRole(), note, now, ct,
                BookingActions.ResolveDispute).ConfigureAwait(false);
        }
        else
        {
            booking.Status = BookingStatus.Completed;
            history.Record(booking, from, BookingActions.ResolveDispute, staffId, currentUser.StaffRole(), now,
                note: note.Length > 500 ? note[..500] : note);
        }

        booking.HasOpenDispute = false;
        return booking;
    }

    /// <summary>POST /admin/cases/{id}/close: support contacts and completion follow-ups only.</summary>
    public async Task<CaseStatusAnswer> CloseAsync(Guid caseId, string? ifMatch, CaseCloseRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        if (found.Type is not (CaseType.ContactSupport or CaseType.CompletionFollowUp))
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.WrongCaseType,
                "Disputes, complaints and no-shows are settled with Resolve.");
        }

        SupportCase? supportCase = null;
        await InTransactionAsync(async token =>
        {
            supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(supportCase.RowVersion));
            if (!CaseCore.IsOpen(supportCase))
            {
                throw CaseCore.StateError(supportCase, "This case is already closed.");
            }

            var now = clock.UtcNow.UtcDateTime;
            var staffId = currentUser.RequireUserId();
            supportCase.Status = CaseStatus.Resolved;
            supportCase.ResolvedAt = now;
            supportCase.InfoRequestDueAt = null;
            supportCase.FirstRespondedAt ??= now;
            db.Set<CaseMessage>().Add(new CaseMessage
            {
                CaseId = supportCase.Id, AuthorUserId = staffId, Visibility = CaseMessageVisibility.Parties,
                Body = input.OutcomeNote!.Trim(),
            });
            core.Announce(supportCase, "close");
            audit.Add("case.close", nameof(SupportCase), supportCase.PublicId.ToString(), staffId, currentUser.StaffRole(),
                after: new { status = supportCase.Status.ToString() });
        }, ct).ConfigureAwait(false);
        return new CaseStatusAnswer(supportCase!.Status.ToString());
    }

    /// <summary>POST /admin/cases/{id}/assign: to an active staff member with the support permission.</summary>
    public async Task<CaseAssigned> AssignAsync(Guid caseId, CaseAssignRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var agent = await AgentForAsync(input.AgentId!.Value, ct).ConfigureAwait(false);
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        DateTime assignedAt = default;
        await InTransactionAsync(async token =>
        {
            var supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            assignedAt = Assign(supportCase, agent, input.Note);
        }, ct).ConfigureAwait(false);
        return new CaseAssigned(new CaseAgent(agent.PublicId, agent.FullName ?? ""), assignedAt);
    }

    /// <summary>POST /admin/cases/assign: each case on its own; closed or unknown ones are reported, not fatal.</summary>
    public async Task<CaseBulkAssigned> BulkAssignAsync(CaseBulkAssignRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var agent = await AgentForAsync(input.AgentId!.Value, ct).ConfigureAwait(false);
        var assigned = new List<Guid>();
        var failed = new List<CaseAssignFailure>();
        foreach (var caseId in input.CaseIds!.Distinct())
        {
            var found = await db.Set<SupportCase>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == caseId, ct)
                .ConfigureAwait(false);
            if (found is null)
            {
                failed.Add(new CaseAssignFailure(caseId, ErrorCodes.NotFound));
                continue;
            }

            try
            {
                await InTransactionAsync(async token =>
                {
                    var supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
                    Assign(supportCase, agent, input.Note);
                }, ct).ConfigureAwait(false);
                assigned.Add(caseId);
            }
            catch (AppException error)
            {
                db.ChangeTracker.Clear();
                failed.Add(new CaseAssignFailure(caseId, error.Code));
            }
        }

        return new CaseBulkAssigned(assigned, failed);
    }

    private DateTime Assign(SupportCase supportCase, User agent, string? note)
    {
        if (!CaseCore.IsOpen(supportCase))
        {
            throw CaseCore.StateError(supportCase, "A closed case can't be assigned.");
        }

        var now = clock.UtcNow.UtcDateTime;
        var before = supportCase.AssignedToUserId;
        supportCase.AssignedToUserId = agent.Id;
        supportCase.AssignedByUserId = currentUser.RequireUserId();
        supportCase.AssignedAt = now;
        audit.Add("case.assign", nameof(SupportCase), supportCase.PublicId.ToString(), currentUser.UserId,
            currentUser.StaffRole(), before: new { assignedTo = before }, after: new { assignedTo = agent.PublicId },
            note: string.IsNullOrWhiteSpace(note) ? null : note.Trim());
        return now;
    }

    /// <summary>Active support agents for the assign picker, by name, with their open case counts.</summary>
    public async Task<CaseAgentOptions> AgentsAsync(CancellationToken ct)
    {
        var staff = await db.Set<User>().AsNoTracking()
            .Where(u => u.IsStaff && u.Status == UserStatus.Active)
            .Select(u => new { u.Id, u.PublicId, u.FullName })
            .ToListAsync(ct).ConfigureAwait(false);
        var agentIds = await core.SupportAgentsAsync(staff.Select(s => s.Id).ToList(), ct).ConfigureAwait(false);
        var open = await db.Set<SupportCase>().AsNoTracking()
            .Where(c => c.AssignedToUserId != null && agentIds.Contains(c.AssignedToUserId.Value)
                        && CaseCore.OpenStatuses.Contains(c.Status))
            .GroupBy(c => c.AssignedToUserId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct).ConfigureAwait(false);
        return new CaseAgentOptions(staff.Where(s => agentIds.Contains(s.Id))
            .OrderBy(s => s.FullName, StringComparer.CurrentCulture)
            .Select(s => new CaseAgentOption(s.PublicId, s.FullName ?? "", open.GetValueOrDefault(s.Id)))
            .ToList());
    }

    private async Task<User> AgentForAsync(Guid agentId, CancellationToken ct)
    {
        var agent = await db.Set<User>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.PublicId == agentId && u.IsStaff && u.Status == UserStatus.Active, ct)
            .ConfigureAwait(false);
        if (agent is null || !(await core.SupportAgentsAsync([agent.Id], ct).ConfigureAwait(false)).Contains(agent.Id))
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.NotASupportAgent,
                "Choose an active staff member who works on support cases.").WithDetail("field", "agentId");
        }

        return agent;
    }

    private async Task<long?> ProviderOfAsync(SupportCase supportCase, CancellationToken ct) =>
        supportCase.BookingId is { } bookingId
            ? await db.Set<Booking>().AsNoTracking().Where(b => b.Id == bookingId).Select(b => (long?)b.ProviderId)
                .FirstAsync(ct).ConfigureAwait(false)
            : null;

    private async Task InTransactionAsync(Func<CancellationToken, Task> step, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await step(token).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
