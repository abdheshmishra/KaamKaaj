using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>A dispute outcome after checking (UX-22): type, amount for money outcomes, who is at fault, free text.</summary>
internal sealed record CaseOutcome(DisputeOutcomeType Type, decimal? Amount, FaultParty? Fault, string? Details);

/// <summary>Money on a case's booking, as the outcome rules need it (FR-DSP-012).</summary>
internal sealed record CaseMoney(
    bool MoneyPaid,
    decimal AmountPaid,
    decimal AmountDue,
    PaymentMethod Method,
    decimal Refundable,
    bool CanReduce,
    IReadOnlyList<(Payment Item, decimal Refundable)> RefundableItems)
{
    public IReadOnlyList<string> AllowedMoneyOutcomes =>
        MoneyPaid
            ? Refundable > 0 ? [nameof(DisputeOutcomeType.PartialRefund), nameof(DisputeOutcomeType.FullRefund)] : []
            : CanReduce ? [nameof(DisputeOutcomeType.PriceReduction)] : [];
}

/// <summary>
/// What admins and support agents share when they work on a case (§9, §16): finding it (an agent only ever sees cases
/// assigned to them, anything else is "not found"), the SLA clock, the activity list, the money on its booking, the
/// outcome rules, internal notes, asking a party for information and reading the booking chat.
/// </summary>
public sealed class CaseCore(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    AuditTrail audit,
    OutboxWriter outbox,
    BookingCharges charges,
    RefundService refunds)
{
    public const string OutcomesInvalid = "OUTCOMES_INVALID";
    public const string WrongCaseType = "WRONG_CASE_TYPE";
    public const string NotASupportAgent = "NOT_A_SUPPORT_AGENT";
    public const string ChatNotAvailable = "CHAT_NOT_AVAILABLE";
    public const string BookingStillActive = "BOOKING_STILL_ACTIVE";
    public const string AccessNotice = "Your access to this chat is logged.";
    public const string SupportPermission = "cases.assigned";

    internal static readonly System.Text.Json.JsonSerializerOptions JsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>Less than this much time left on a due date counts as "at risk".</summary>
    public static readonly TimeSpan AtRiskWindow = TimeSpan.FromHours(1);

    internal static readonly CaseStatus[] OpenStatuses =
        [CaseStatus.Open, CaseStatus.UnderReview, CaseStatus.AwaitingInformation];

    internal static readonly CaseType[] ResolvableTypes = [CaseType.Dispute, CaseType.Complaint, CaseType.NoShow];

    internal static readonly DisputeOutcomeType[] MoneyOutcomes =
        [DisputeOutcomeType.PriceReduction, DisputeOutcomeType.PartialRefund, DisputeOutcomeType.FullRefund];

    /// <summary>A booking a case can be settled on: the job is over one way or another.</summary>
    internal static readonly BookingStatus[] SettledBookingStatuses =
        [BookingStatus.Disputed, BookingStatus.Completed, BookingStatus.Refunded, BookingStatus.Cancelled];

    // ---------- finding ----------

    /// <summary>Any case (admins), or only one assigned to <paramref name="agentUserId"/> (support): else 404.</summary>
    internal async Task<SupportCase> FindAsync(Guid caseId, long? agentUserId, CancellationToken ct) =>
        await db.Set<SupportCase>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.PublicId == caseId && (agentUserId == null || c.AssignedToUserId == agentUserId), ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    internal async Task<SupportCase> TrackedAsync(long id, CancellationToken ct)
    {
        var supportCase = await db.Set<SupportCase>().FirstAsync(c => c.Id == id, ct).ConfigureAwait(false);
        await db.Entry(supportCase).ReloadAsync(ct).ConfigureAwait(false);
        return supportCase;
    }

    internal static bool IsOpen(SupportCase supportCase) => OpenStatuses.Contains(supportCase.Status);

    internal static AppException StateError(SupportCase supportCase, string message) =>
        new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition, message)
            .WithDetail("currentStatus", supportCase.Status.ToString());

    internal static AppException Closed() =>
        new AppException(ErrorKind.Conflict, CaseService.CaseClosed, "This case is closed.");

    // ---------- SLA (D-023) ----------

    internal static bool Overdue(SupportCase c, DateTime now) =>
        IsOpen(c) && ((c.FirstRespondedAt == null && c.FirstResponseDueAt < now) || c.ResolutionDueAt < now);

    internal static bool AtRisk(SupportCase c, DateTime now) =>
        IsOpen(c) && ((c.FirstRespondedAt == null && c.FirstResponseDueAt < now + AtRiskWindow)
                      || c.ResolutionDueAt < now + AtRiskWindow);

    internal static string SlaStatus(SupportCase c, DateTime now) =>
        Overdue(c, now) ? "Overdue" : AtRisk(c, now) ? "AtRisk" : "OnTime";

    internal static CaseSla Sla(SupportCase c, DateTime now) =>
        new(c.FirstResponseDueAt, c.FirstRespondedAt, c.ResolutionDueAt, Overdue(c, now), SlaStatus(c, now));

    // ---------- reading ----------

    /// <summary>
    /// The case's messages as staff see them, oldest first. Internal notes only when asked for (never for parties).
    /// </summary>
    internal async Task<IReadOnlyList<CaseActivity>> ActivityAsync(SupportCase supportCase, CancellationToken ct)
    {
        var messages = await db.Set<CaseMessage>().AsNoTracking().Where(m => m.CaseId == supportCase.Id)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).ToListAsync(ct).ConfigureAwait(false);
        var authorIds = messages.Where(m => m.AuthorUserId != null).Select(m => m.AuthorUserId!.Value).Distinct().ToList();
        var authors = await db.Set<User>().AsNoTracking().Where(u => authorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName, u.IsStaff }).ToDictionaryAsync(u => u.Id, ct).ConfigureAwait(false);
        var agents = await SupportAgentsAsync(authors.Values.Where(a => a.IsStaff).Select(a => a.Id).ToList(), ct)
            .ConfigureAwait(false);
        var fileIds = messages.Where(m => m.FileId != null).Select(m => m.FileId!.Value).ToList();
        var files = await db.Set<StoredFile>().AsNoTracking().Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.PublicId, ct).ConfigureAwait(false);
        var raisedByCustomer = supportCase.RaisedByRole == ActorRoles.Customer;
        return messages.Select(m =>
        {
            string role;
            string? name = null;
            if (m.AuthorUserId is not { } authorId || !authors.TryGetValue(authorId, out var author))
            {
                role = ActorRoles.System;
            }
            else if (author.IsStaff)
            {
                role = agents.Contains(authorId) ? ActorRoles.Support : ActorRoles.Admin;
                name = author.FullName;
            }
            else
            {
                var isRaiser = authorId == supportCase.RaisedByUserId;
                role = isRaiser == raisedByCustomer || (supportCase.RaisedByUserId == null && authorId == supportCase.AgainstUserId)
                    ? ActorRoles.Customer
                    : ActorRoles.Provider;
                name = AdminBookingService.ShortName(author.FullName);
            }

            var kind = m.Visibility == CaseMessageVisibility.Internal ? "InternalNote"
                : role is ActorRoles.Support or ActorRoles.Admin ? "StaffMessage" : "PartyMessage";
            return new CaseActivity(kind, role, name, m.Body,
                m.FileId is { } fileId && files.TryGetValue(fileId, out var publicId) ? publicId : null, m.CreatedAt);
        }).ToList();
    }

    /// <summary>The first message of the person who raised the case (its description) and every photo on it.</summary>
    internal static (string? Description, IReadOnlyList<Guid> EvidenceFileIds) DescriptionOf(SupportCase supportCase,
        IReadOnlyList<CaseActivity> activity)
    {
        var description = supportCase.RaisedByUserId is null
            ? activity.FirstOrDefault(a => a.FromRole == ActorRoles.System)?.Body
            : activity.FirstOrDefault(a => a.Kind == "PartyMessage" && a.Body != null)?.Body;
        return (description, activity.Where(a => a.FileId != null).Select(a => a.FileId!.Value).ToList());
    }

    internal async Task<string?> CategoryAsync(SupportCase supportCase, CancellationToken ct) =>
        supportCase.CategoryReasonCodeId is { } id
            ? await db.Set<Core.Operations.ReasonCode>().AsNoTracking().Where(r => r.Id == id).Select(r => r.LabelEn)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

    /// <summary>Which of these staff hold the support-agent permission.</summary>
    internal async Task<HashSet<long>> SupportAgentsAsync(IReadOnlyCollection<long> staffIds, CancellationToken ct) =>
        staffIds.Count == 0
            ? []
            : (await (from grant in db.Set<StaffPermission>().AsNoTracking()
                      join permission in db.Set<Permission>().AsNoTracking() on grant.PermissionId equals permission.Id
                      where staffIds.Contains(grant.UserId) && grant.RevokedAt == null && permission.Code == SupportPermission
                      select grant.UserId).ToListAsync(ct).ConfigureAwait(false)).ToHashSet();

    internal async Task<CaseAgent?> AgentAsync(long? userId, CancellationToken ct) =>
        userId is { } id
            ? await db.Set<User>().AsNoTracking().Where(u => u.Id == id)
                .Select(u => new CaseAgent(u.PublicId, u.FullName ?? "")).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

    // ---------- money (FR-DSP-012) ----------

    /// <summary>
    /// Money counts as paid when an item is Paid / refunded / in a cash mismatch, or the provider has recorded cash.
    /// Nothing paid: the amount due is the job price (still to be confirmed, or a Pending item); a price reduction
    /// fits only a disputed or completed booking.
    /// </summary>
    internal async Task<CaseMoney> MoneyAsync(Booking booking, CancellationToken ct)
    {
        var items = await db.Set<Payment>().Where(p => p.BookingId == booking.Id && BookingCharges.LiveStatuses.Contains(p.Status))
            .OrderBy(p => p.Purpose == PaymentPurpose.BookingPayment ? 0 : 1).ThenBy(p => p.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var moneyPaid = items.Any(i => i.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded
                                           or PaymentStatus.Refunded or PaymentStatus.CashMismatch
                                       || i.CashRecordedAmount != null);
        var paid = items.Where(i => i.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded)
            .ToList();
        var refundable = new List<(Payment, decimal)>();
        foreach (var item in paid.Where(i => i.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded))
        {
            var left = await refunds.RefundableAsync(item, ct).ConfigureAwait(false);
            if (left > 0)
            {
                refundable.Add((item, left));
            }
        }

        decimal due = 0;
        if (!moneyPaid)
        {
            var jobItem = items.FirstOrDefault(i => i.Purpose == PaymentPurpose.BookingPayment && i.Status == PaymentStatus.Pending);
            due = jobItem?.Amount
                  ?? (booking.Status == BookingStatus.Disputed && booking.CompletedAt == null
                      ? booking.FinalAmount ?? booking.EstimatedTotal ?? 0
                      : 0);
        }

        var canReduce = !moneyPaid && due > 0 && booking.Status is BookingStatus.Disputed or BookingStatus.Completed;
        return new CaseMoney(moneyPaid, paid.Sum(i => i.Amount), due, booking.PaymentMethod,
            refundable.Sum(r => r.Item2), canReduce, refundable);
    }

    internal static CasePaymentView PaymentView(CaseMoney money) =>
        new(money.MoneyPaid, money.AmountPaid, money.AmountDue, money.Method.ToString(), money.Refundable,
            money.AllowedMoneyOutcomes);

    // ---------- outcome rules (§9 resolve, §16 recommend) ----------

    /// <summary>
    /// At least one outcome; NoAction alone; each type once; at most one money outcome, with who is at fault. Nothing
    /// paid yet: only a price reduction (more than 0, less than the amount due). Paid: only a refund (up to what is
    /// left), never a reduction.
    /// </summary>
    internal static List<CaseOutcome> CheckOutcomes(IReadOnlyList<CaseOutcomeInput>? inputs, CaseMoney money)
    {
        if (inputs is null || inputs.Count == 0)
        {
            throw Invalid("outcomes", "Choose at least one outcome.");
        }

        var outcomes = new List<CaseOutcome>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            if (!Enum.TryParse<DisputeOutcomeType>(input.Outcome, true, out var type) || !Enum.IsDefined(type)
                || int.TryParse(input.Outcome, out _))
            {
                throw Invalid($"outcomes[{i}].outcome", "This outcome is not on the list.");
            }

            if (outcomes.Any(o => o.Type == type))
            {
                throw Invalid($"outcomes[{i}].outcome", "Each outcome can be chosen once.");
            }

            FaultParty? fault = null;
            decimal? amount = null;
            if (MoneyOutcomes.Contains(type))
            {
                if (!Enum.TryParse<FaultParty>(input.FaultParty, true, out var party) || !Enum.IsDefined(party)
                    || int.TryParse(input.FaultParty, out _))
                {
                    throw FieldErrors.Invalid($"outcomes[{i}].faultParty", "REQUIRED",
                        "Say who is at fault: Provider or Platform.");
                }

                fault = party;
                amount = MoneyAmount(type, input.Amount, money, i);
            }

            var details = string.IsNullOrWhiteSpace(input.Details) ? null : input.Details.Trim();
            if (details is { Length: > 500 })
            {
                throw Invalid($"outcomes[{i}].details", "Details can be up to 500 characters.");
            }

            outcomes.Add(new CaseOutcome(type, amount, fault, details));
        }

        if (outcomes.Any(o => o.Type == DisputeOutcomeType.NoAction) && outcomes.Count > 1)
        {
            throw Invalid("outcomes", "No action can't be combined with other outcomes.");
        }

        if (outcomes.Count(o => MoneyOutcomes.Contains(o.Type)) > 1)
        {
            throw Invalid("outcomes", "Choose at most one money outcome.");
        }

        return outcomes;
    }

    private static decimal MoneyAmount(DisputeOutcomeType type, decimal? amount, CaseMoney money, int index)
    {
        if (type == DisputeOutcomeType.PriceReduction)
        {
            if (money.MoneyPaid || !money.CanReduce)
            {
                throw new AppException(ErrorKind.BusinessRule, RefundService.NotApplicable,
                    money.MoneyPaid ? "Money is already paid: refund instead of reducing the price."
                        : "There is no price to reduce on this booking.");
            }

            if (amount is not { } reduction || reduction <= 0 || decimal.Round(reduction, 2) != reduction
                || reduction >= money.AmountDue)
            {
                throw Invalid($"outcomes[{index}].amount",
                    $"The reduction must be more than 0 and less than {money.AmountDue:0.##}.");
            }

            return reduction;
        }

        if (!money.MoneyPaid || money.Refundable <= 0)
        {
            throw new AppException(ErrorKind.BusinessRule, RefundService.NotApplicable,
                money.MoneyPaid ? "Nothing paid can be refunded yet (the cash is still being settled)."
                    : "Nothing has been paid yet: reduce the price instead.");
        }

        if (type == DisputeOutcomeType.FullRefund)
        {
            return money.Refundable;
        }

        if (amount is not { } refund || refund <= 0 || decimal.Round(refund, 2) != refund)
        {
            throw Invalid($"outcomes[{index}].amount", "Enter the amount to refund.");
        }

        if (refund > money.Refundable)
        {
            throw new AppException(ErrorKind.BusinessRule, RefundService.ExceedsRefundable,
                    "The refund is more than what is left to refund.")
                .WithDetail("refundable", money.Refundable);
        }

        return refund;
    }

    private static AppException Invalid(string field, string message) =>
        new AppException(ErrorKind.BusinessRule, OutcomesInvalid, message).WithDetail("field", field);

    /// <summary>A refund amount split over the paid items, job price first.</summary>
    internal static List<(Payment Item, decimal Amount)> Allocate(CaseMoney money, decimal amount)
    {
        var parts = new List<(Payment, decimal)>();
        var left = amount;
        foreach (var (item, refundable) in money.RefundableItems)
        {
            if (left <= 0)
            {
                break;
            }

            var part = Math.Min(left, refundable);
            parts.Add((item, part));
            left -= part;
        }

        return parts;
    }

    // ---------- shared actions ----------

    /// <summary>An internal note: staff only, never shown to the parties.</summary>
    internal async Task<CaseNoteAdded> AddNoteAsync(SupportCase supportCase, string body, CancellationToken ct)
    {
        var note = new CaseMessage
        {
            CaseId = supportCase.Id,
            AuthorUserId = currentUser.RequireUserId(),
            Visibility = CaseMessageVisibility.Internal,
            Body = body.Trim(),
        };
        db.Set<CaseMessage>().Add(note);
        audit.Add("case.note", nameof(SupportCase), supportCase.PublicId.ToString(), note.AuthorUserId,
            currentUser.StaffRole(), after: new { visibility = "Internal" });
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return new CaseNoteAdded(note.PublicId, note.CreatedAt);
    }

    /// <summary>
    /// Asks a party for information: a message the parties see, the case waits (AwaitingInformation) until the end of
    /// the support day on the due date, and the first answer is recorded for the SLA.
    /// </summary>
    internal async Task<CaseInfoRequested> RequestInfoAsync(SupportCase found, CaseInfoRequest input, bool asSupport,
        CancellationToken ct)
    {
        var to = input.To!.Trim();
        if (found.BookingId is null && !to.Equals("Customer", StringComparison.OrdinalIgnoreCase))
        {
            throw FieldErrors.Invalid("to", "INVALID_VALUE", "A support contact can only ask the person who sent it.");
        }

        var staffId = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        var firstResponse = false;
        SupportCase? supportCase = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            supportCase = await TrackedAsync(found.Id, token).ConfigureAwait(false);
            if (!IsOpen(supportCase))
            {
                throw asSupport ? Closed() : StateError(supportCase, "This case is already closed.");
            }

            var day = input.DueDate ?? NepalCalendar.Today(clock).AddDays(1);
            supportCase.InfoRequestDueAt = NepalCalendar.StartOfDayUtc(day).AddHours(18);
            supportCase.Status = CaseStatus.AwaitingInformation;
            firstResponse = supportCase.FirstRespondedAt is null;
            supportCase.FirstRespondedAt ??= now;
            var prefix = to.ToLowerInvariant() switch
            {
                "customer" when supportCase.BookingId is not null => "For the customer: ",
                "provider" => "For the provider: ",
                _ => "",
            };
            var message = new CaseMessage
            {
                CaseId = supportCase.Id,
                AuthorUserId = staffId,
                Visibility = CaseMessageVisibility.Parties,
                Body = prefix + input.Message!.Trim(),
            };
            db.Set<CaseMessage>().Add(message);
            outbox.Add("case.message", new { caseId = supportCase.PublicId, caseNumber = supportCase.CaseNumber },
                $"case.message:{message.PublicId}");
            audit.Add("case.request-info", nameof(SupportCase), supportCase.PublicId.ToString(), staffId,
                currentUser.StaffRole(), after: new { to, dueAtUtc = supportCase.InfoRequestDueAt });
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new CaseInfoRequested(supportCase!.Status.ToString(), supportCase.InfoRequestDueAt, firstResponse);
    }

    /// <summary>
    /// The booking chat through a dispute or complaint case: read-only, reported messages marked, every read audited
    /// (D-018). Pages go forward from the first message; the cursor is the last message id seen.
    /// </summary>
    internal async Task<CaseChat> ChatAsync(SupportCase supportCase, string? cursor, int? limit, CancellationToken ct)
    {
        if (supportCase.BookingId is not { } bookingId || supportCase.Type is not (CaseType.Dispute or CaseType.Complaint))
        {
            throw new AppException(ErrorKind.NotFound, ChatNotAvailable, "There is no chat to read for this case.");
        }

        var take = Math.Clamp(limit ?? 50, 1, 100);
        long after = 0;
        if (!string.IsNullOrEmpty(cursor) && !long.TryParse(cursor, out after))
        {
            throw FieldErrors.Invalid("cursor", "INVALID_VALUE");
        }

        var conversation = await db.Set<Conversation>().AsNoTracking().Where(c => c.BookingId == bookingId)
            .Select(c => (long?)c.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var rows = conversation is { } conversationId
            ? await db.Set<ChatMessage>().AsNoTracking().Where(m => m.ConversationId == conversationId && m.Id > after)
                .OrderBy(m => m.Id).Take(take + 1).ToListAsync(ct).ConfigureAwait(false)
            : [];
        string? next = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            next = rows[^1].Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var senderIds = rows.Select(r => r.SenderUserId).Distinct().ToList();
        var roles = conversation is { } cid
            ? await db.Set<ConversationMember>().AsNoTracking().Where(m => m.ConversationId == cid && senderIds.Contains(m.UserId))
                .ToDictionaryAsync(m => m.UserId, m => m.MemberRole, ct).ConfigureAwait(false)
            : [];
        var names = await db.Set<User>().AsNoTracking().Where(u => senderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct).ConfigureAwait(false);
        var fileIds = rows.Where(r => r.FileId != null).Select(r => r.FileId!.Value).ToList();
        var files = await db.Set<StoredFile>().AsNoTracking().Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.PublicId, ct).ConfigureAwait(false);

        await audit.RecordNowAsync("chat.access", nameof(SupportCase), supportCase.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(), new { messages = rows.Count }, ct).ConfigureAwait(false);
        return new CaseChat(rows.Select(r => new CaseChatLine(r.PublicId,
                roles.TryGetValue(r.SenderUserId, out var role) ? (role == ChatMemberRole.Customer ? "Customer" : "Provider") : "Provider",
                AdminBookingService.ShortName(names.GetValueOrDefault(r.SenderUserId)), r.Body,
                r.FileId is { } f && files.TryGetValue(f, out var publicId) ? publicId : null, r.CreatedAt,
                r.ReportedAt != null)).ToList(),
            next, AccessNotice);
    }

    /// <summary>The parties hear that the case moved on (status change).</summary>
    internal void Announce(SupportCase supportCase, string what) =>
        outbox.Add("case.updated",
            new { caseId = supportCase.PublicId, caseNumber = supportCase.CaseNumber, status = supportCase.Status.ToString(), what },
            $"case.updated:{supportCase.PublicId}:{what}:{Guid.CreateVersion7()}");

    internal BookingCharges Charges => charges;

    internal RefundService Refunds => refunds;
}
