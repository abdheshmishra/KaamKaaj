using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Settling a dispute, complaint or no-show with one or more outcomes (§9 resolve, UX-22, FR-DSP-009, FR-DSP-012,
/// FR-DSP-013, FR-PAY-017; D-117):
/// <list type="bullet">
/// <item>a Disputed booking ends Completed (manual completion, the amount due made now if the dispute came at
/// hand-in), or Refunded when a refund is part of the outcome;</item>
/// <item>refunds are requested through the refund service (approved or recorded afterwards on the refund screens,
/// where the ledger lines are posted);</item>
/// <item>a price reduction (nothing paid yet) re-posts what is due (L-1p or L-1q);</item>
/// <item>rework makes a free follow-up booking request to the same provider;</item>
/// <item>penalties are free text in the resolution note (OD-06b); the payment pause ends.</item>
/// </list>
/// The preview runs the same checks and sums without changing anything.
/// </summary>
public sealed class DisputeResolutionService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    AuditTrail audit,
    CaseCore core,
    AdminCaseService cases,
    IBookingCalendar calendar,
    BookingSnapshots snapshots,
    BookingHistory history)
{
    private sealed record Plan(
        SupportCase Case,
        Booking Booking,
        CaseMoney Money,
        List<CaseOutcome> Outcomes,
        CaseReworkInput? Rework,
        TimeSlot? ReworkSlot,
        BookingStatus FinalStatus);

    /// <summary>POST /admin/cases/{id}/resolve/preview.</summary>
    public async Task<CaseResolutionPreview> PreviewAsync(Guid caseId, CaseResolveRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        var booking = await BookingOfAsync(found, ct).ConfigureAwait(false);
        var plan = await PlanAsync(found, booking, input, ct).ConfigureAwait(false);
        var refunds = new List<RefundPreview>();
        PriceReductionPreview? reduction = null;
        foreach (var outcome in plan.Outcomes.Where(o => o.Amount is not null))
        {
            if (outcome.Type == DisputeOutcomeType.PriceReduction)
            {
                reduction = Reduction(booking, plan.Money.AmountDue, outcome.Amount!.Value, outcome.Fault!.Value);
                continue;
            }

            foreach (var (item, amount) in CaseCore.Allocate(plan.Money, outcome.Amount!.Value))
            {
                var (_, back) = RefundService.Split(item, booking, amount);
                var provider = outcome.Fault == FaultParty.Provider;
                refunds.Add(new RefundPreview(amount,
                    item.Method == PaymentMethod.Online ? nameof(RefundMethod.ProviderReversal) : nameof(RefundMethod.ManualTransfer),
                    outcome.Fault!.Value.ToString(), back, provider ? amount - back : 0, provider ? 0 : amount - back));
            }
        }

        var effect = refunds.Count > 0 ? "Refund requests are made; their ledger entries are added when each refund is approved or recorded. Nothing is edited."
            : reduction is not null ? "What is due is reversed and posted again at the reduced price. Nothing is edited."
            : booking.Status == BookingStatus.Disputed && booking.CompletedAt is null ? "The job is completed now and the full amount becomes due."
            : "No money changes.";
        return new CaseResolutionPreview(plan.Money.MoneyPaid, plan.FinalStatus.ToString(), refunds, reduction,
            plan.Rework is { } rework ? new FollowUpPreview(rework.TargetDate!.Value, rework.Note!.Trim()) : null,
            effect, booking.HasOpenDispute);
    }

    /// <summary>POST /admin/cases/{id}/resolve.</summary>
    public async Task<CaseResolved> ResolveAsync(Guid caseId, string? ifMatch, CaseResolveRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await core.FindAsync(caseId, null, ct).ConfigureAwait(false);
        var bookingKey = await BookingOfAsync(found, ct).ConfigureAwait(false);
        var staffId = currentUser.RequireUserId();
        var role = currentUser.StaffRole();
        SupportCase? supportCase = null;
        Booking? booking = null;
        var made = new List<Refund>();
        PriceReductionPreview? reduction = null;
        Booking? followUp = null;

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await calendar.LockProviderAsync(bookingKey.ProviderId, token).ConfigureAwait(false);
            supportCase = await core.TrackedAsync(found.Id, token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(supportCase.RowVersion));
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingKey.Id, token).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(token).ConfigureAwait(false);
            var plan = await PlanAsync(supportCase, booking, input, token).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            var reason = input.ReasonToParties!.Trim();
            var before = new { caseStatus = supportCase.Status.ToString(), bookingStatus = booking.Status.ToString() };

            // 1. A disputed booking ends Completed first (the completion steps run if it never completed).
            await cases.EndDisputeAsync(supportCase, staffId, reason, now, token).ConfigureAwait(false);
            if (supportCase.Type == CaseType.Dispute)
            {
                booking.HasOpenDispute = false;
            }

            // 2. Money.
            var refundIds = new Dictionary<DisputeOutcomeType, long>();
            foreach (var outcome in plan.Outcomes.Where(o => o.Amount is not null))
            {
                if (outcome.Type == DisputeOutcomeType.PriceReduction)
                {
                    reduction = Reduction(booking, plan.Money.AmountDue, outcome.Amount!.Value, outcome.Fault!.Value);
                    await core.Charges.ReducePriceAsync(booking, outcome.Amount.Value, outcome.Fault.Value, token)
                        .ConfigureAwait(false);
                    continue;
                }

                // Amounts are worked out again on the tracked items, now inside the lock.
                var money = await core.MoneyAsync(booking, token).ConfigureAwait(false);
                foreach (var (item, amount) in CaseCore.Allocate(money, outcome.Amount!.Value))
                {
                    made.Add(await core.Refunds.AddRequestAsync(item, booking, amount, outcome.Fault!.Value,
                        supportCase.Id, reason.Length > 500 ? reason[..500] : reason, token).ConfigureAwait(false));
                }
            }

            if (made.Count > 0)
            {
                await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
                refundIds[plan.Outcomes.First(o => o.Type is DisputeOutcomeType.PartialRefund or DisputeOutcomeType.FullRefund).Type] =
                    made[0].Id;
                if (booking.Status == BookingStatus.Completed)
                {
                    var from = booking.Status;
                    booking.Status = BookingStatus.Refunded;
                    history.Record(booking, from, BookingActions.ResolveDispute, staffId, role, now,
                        note: reason.Length > 500 ? reason[..500] : reason, repeatKey: "refunded");
                }
            }

            // 3. Rework: a free follow-up request to the same provider.
            if (plan.ReworkSlot is { } slot)
            {
                followUp = await FollowUpAsync(booking, slot, plan.Rework!.Note!.Trim(), staffId, role, now, token)
                    .ConfigureAwait(false);
            }

            // 4. The record of the decision, the case and the messages.
            var resolution = new DisputeResolution
            {
                CaseId = supportCase.Id,
                ResolvedByUserId = staffId,
                ResolvedAt = now,
                ReasonNote = Note(reason, plan.Outcomes),
                FinalBookingStatus = booking.Status switch
                {
                    BookingStatus.Refunded => DisputeFinalStatus.Refunded,
                    BookingStatus.Cancelled => DisputeFinalStatus.Cancelled,
                    _ => DisputeFinalStatus.Completed,
                },
                FollowUpBookingId = followUp?.Id,
            };
            db.Set<DisputeResolution>().Add(resolution);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            foreach (var outcome in plan.Outcomes)
            {
                db.Set<DisputeOutcome>().Add(new DisputeOutcome
                {
                    ResolutionId = resolution.Id,
                    Outcome = outcome.Type,
                    FaultParty = outcome.Fault,
                    Amount = outcome.Amount,
                    RefundId = refundIds.TryGetValue(outcome.Type, out var refundId) ? refundId : null,
                });
            }

            supportCase.Status = CaseStatus.Resolved;
            supportCase.ResolvedAt = now;
            supportCase.InfoRequestDueAt = null;
            supportCase.FirstRespondedAt ??= now;
            db.Set<CaseMessage>().Add(new CaseMessage
            {
                CaseId = supportCase.Id, AuthorUserId = staffId, Visibility = CaseMessageVisibility.Parties, Body = reason,
            });
            if (!string.IsNullOrWhiteSpace(input.InternalNote))
            {
                db.Set<CaseMessage>().Add(new CaseMessage
                {
                    CaseId = supportCase.Id, AuthorUserId = staffId, Visibility = CaseMessageVisibility.Internal,
                    Body = input.InternalNote.Trim(),
                });
            }

            core.Announce(supportCase, "resolve");
            audit.Add("case.resolve", nameof(SupportCase), supportCase.PublicId.ToString(), staffId, role,
                before: before,
                after: new
                {
                    caseStatus = supportCase.Status.ToString(), bookingStatus = booking.Status.ToString(),
                    outcomes = plan.Outcomes.Select(o => new { outcome = o.Type.ToString(), o.Amount, fault = o.Fault?.ToString() }),
                });
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new CaseResolved(supportCase!.Status.ToString(), booking!.Status.ToString(),
            booking.CompletionMethod?.ToString(),
            made.Select(r => new CaseRefundMade(r.PublicId, r.Amount, r.FaultParty.ToString(), r.Method.ToString(),
                r.Status.ToString())).ToList(),
            reduction,
            followUp is null ? null : new CaseFollowUpBooking(followUp.PublicId, followUp.BookingNumber, followUp.SlotStart));
    }

    // ---------- rules ----------

    private async Task<Booking> BookingOfAsync(SupportCase supportCase, CancellationToken ct)
    {
        if (!CaseCore.ResolvableTypes.Contains(supportCase.Type) || supportCase.BookingId is not { } bookingId)
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.WrongCaseType,
                "Only disputes, complaints and no-shows about a booking are resolved with outcomes; close the others.");
        }

        return await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
    }

    /// <summary>Checks the request against the case and its booking; changes nothing.</summary>
    private async Task<Plan> PlanAsync(SupportCase supportCase, Booking booking, CaseResolveRequest input, CancellationToken ct)
    {
        if (!CaseCore.IsOpen(supportCase))
        {
            throw CaseCore.StateError(supportCase, "This case is already settled.");
        }

        if (!CaseCore.SettledBookingStatuses.Contains(booking.Status))
        {
            throw new AppException(ErrorKind.Conflict, CaseCore.BookingStillActive,
                    "The booking is still going on: cancel it or let it finish before settling the case.")
                .WithDetail("bookingStatus", booking.Status.ToString());
        }

        var money = await core.MoneyAsync(booking, ct).ConfigureAwait(false);
        var outcomes = CaseCore.CheckOutcomes(input.Outcomes, money);
        TimeSlot? slot = null;
        var wantsRework = outcomes.Any(o => o.Type == DisputeOutcomeType.Rework);
        if (wantsRework)
        {
            if (booking.Status == BookingStatus.Cancelled)
            {
                throw new AppException(ErrorKind.BusinessRule, RefundService.NotApplicable,
                    "Rework needs work that was done; this booking was cancelled.");
            }

            slot = ReworkSlot(booking, input.Rework);
        }
        else if (input.Rework is not null)
        {
            throw new AppException(ErrorKind.BusinessRule, CaseCore.OutcomesInvalid, "Add the Rework outcome to plan a visit.")
                .WithDetail("field", "rework");
        }

        var refund = outcomes.Any(o => o.Type is DisputeOutcomeType.PartialRefund or DisputeOutcomeType.FullRefund);
        var final = booking.Status switch
        {
            BookingStatus.Disputed or BookingStatus.Completed => refund ? BookingStatus.Refunded : BookingStatus.Completed,
            _ => booking.Status,
        };
        return new Plan(supportCase, booking, money, outcomes, wantsRework ? input.Rework : null, slot, final);
    }

    /// <summary>The follow-up visit: on the chosen Kathmandu day at the original time of day, in the future.</summary>
    private TimeSlot ReworkSlot(Booking booking, CaseReworkInput? rework)
    {
        if (rework is null || string.IsNullOrWhiteSpace(rework.Note) || rework.Note.Trim().Length is < 10 or > 500)
        {
            throw FieldErrors.Invalid("rework.note", "REQUIRED", "Describe the rework in 10 to 500 characters.");
        }

        if (rework.TargetDate is not { } day)
        {
            throw FieldErrors.Invalid("rework.targetDate", "REQUIRED", "Choose the day for the follow-up visit.");
        }

        var timeOfDay = SlotGrid.ToNepal(booking.SlotStart).TimeOfDay;
        var start = NepalCalendar.StartOfDayUtc(day) + timeOfDay;
        if (start <= clock.UtcNow.UtcDateTime)
        {
            throw FieldErrors.Invalid("rework.targetDate", "IN_THE_PAST", "Choose a day when that time is still ahead.");
        }

        return new TimeSlot(start, start + (booking.SlotEnd - booking.SlotStart));
    }

    private static PriceReductionPreview Reduction(Booking booking, decimal due, decimal reduction, FaultParty fault)
    {
        var commission = BookingCharges.CommissionOn(due, booking.CommissionPercent);
        if (fault == FaultParty.Provider)
        {
            var reduced = BookingCharges.CommissionOn(due - reduction, booking.CommissionPercent);
            return new PriceReductionPreview(reduction, fault.ToString(), due - reduction, due - reduction - reduced, 0);
        }

        var cd = due == 0 ? 0 : Math.Round(commission * reduction / due, 2, MidpointRounding.AwayFromZero);
        return new PriceReductionPreview(reduction, fault.ToString(), due - reduction, due - commission, reduction - cd);
    }

    /// <summary>The reason to the parties, then each penalty's text (OD-06b: penalties are recorded, not enforced).</summary>
    private static string Note(string reason, IEnumerable<CaseOutcome> outcomes)
    {
        var lines = new List<string> { reason };
        lines.AddRange(outcomes.Where(o => o.Type is DisputeOutcomeType.ProviderPenalty or DisputeOutcomeType.CustomerPenalty)
            .Select(o => $"{o.Type}: {o.Details ?? "recorded"}"));
        var note = string.Join("\n", lines);
        return note.Length > 2000 ? note[..2000] : note;
    }

    /// <summary>
    /// A free follow-up booking request to the same provider (FR-DSP-009): the same service and address, no price, no
    /// visit fee, linked to the original. The provider accepts it like any request, so time clashes are checked then.
    /// </summary>
    private async Task<Booking> FollowUpAsync(Booking parent, TimeSlot slot, string note, long staffId, string role,
        DateTime now, CancellationToken ct)
    {
        var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == parent.ProviderId, ct)
            .ConfigureAwait(false);
        var booking = new Booking
        {
            BookingNumber = await calendar.NextBookingNumberAsync(ct).ConfigureAwait(false),
            BookingType = BookingType.FixedPrice,
            CustomerUserId = parent.CustomerUserId,
            ProviderId = parent.ProviderId,
            ServiceId = parent.ServiceId,
            ParentBookingId = parent.Id,
            AddressId = parent.AddressId,
            WardId = parent.WardId,
            AddressText = parent.AddressText,
            Latitude = parent.Latitude,
            Longitude = parent.Longitude,
            SlotStart = slot.StartUtc,
            SlotEnd = slot.EndUtc,
            Description = $"Rework for {parent.BookingNumber}: {note}",
            Quantity = 1,
            UnitPrice = 0,
            EstimatedTotal = 0,
            VisitFee = 0,
            CommissionPercent = parent.CommissionPercent,
            PaymentMethod = parent.PaymentMethod,
            ResponseDueAt = snapshots.ResponseWindow(slot).DueAtUtc,
            AssignDueAt = snapshots.AssignDueAt(provider.Type, slot.StartUtc),
        };
        db.Set<Booking>().Add(booking);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        history.Record(booking, null, BookingActions.Create, staffId, role, now, note: "Rework ordered by support");
        return booking;
    }
}
