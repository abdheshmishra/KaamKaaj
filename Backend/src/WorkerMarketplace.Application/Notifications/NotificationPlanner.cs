using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>
/// Turns one outbox event into the notifications it means (API §10): who hears about it, in their language, with a
/// link to the screen. The person who caused the event is never told about it.
/// </summary>
public sealed class NotificationPlanner(IAppDbContext db)
{
    /// <summary>The notifications to write for this event; empty when nobody needs to hear about it.</summary>
    public async Task<IReadOnlyList<Notification>> PlanAsync(OutboxMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var rule = NotificationCatalog.For(message.MessageType);
        if (rule is null)
        {
            return [];
        }

        using var json = JsonDocument.Parse(message.PayloadJson);
        var subject = await LoadSubjectAsync(message, json.RootElement, ct).ConfigureAwait(false);
        if (subject is null)
        {
            return [];
        }

        var planned = new List<Notification>();
        var told = new HashSet<long>();
        if (message.CreatedByUserId is { } actor)
        {
            told.Add(actor); // the person who did it already knows
        }

        foreach (var audience in rule.Audiences)
        {
            foreach (var (userId, side) in await RecipientsAsync(audience.Who, subject, json.RootElement, ct)
                         .ConfigureAwait(false))
            {
                if (!told.Add(userId))
                {
                    continue;
                }

                var person = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId)
                    .Select(u => new { u.PreferredLanguage }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
                if (person is null)
                {
                    continue;
                }

                var language = person.PreferredLanguage == "ne" ? "ne" : "en";
                var name = side == NotificationSide.Customer
                    ? await ProviderNameForCustomerAsync(audience.Who, subject, json.RootElement, ct).ConfigureAwait(false)
                    : subject.CustomerFirstName;
                planned.Add(new Notification
                {
                    UserId = userId,
                    Side = side,
                    Type = audience.Type ?? rule.Type,
                    Title = Fill(language == "ne" ? audience.Text.TitleNe : audience.Text.TitleEn, name, subject, language),
                    Body = Fill(language == "ne" ? audience.Text.BodyNe : audience.Text.BodyEn, name, subject, language),
                    DeepLink = LinkFor(audience.Link, subject),
                    BookingId = subject.BookingId,
                    CaseId = subject.CaseId,
                    OutboxMessageId = message.Id,
                });
            }
        }

        return planned;
    }

    private static string Fill(string template, string name, Subject subject, string language) =>
        template.Replace("{name}", name, StringComparison.Ordinal)
            .Replace("{service}", LocalText.Pick(language, subject.ServiceEn, subject.ServiceNe) ?? "", StringComparison.Ordinal)
            .Replace("{case}", subject.CaseNumber ?? "", StringComparison.Ordinal);

    private static string? LinkFor(LinkTarget target, Subject s) => target switch
    {
        LinkTarget.Booking when s.BookingPublicId is { } b => $"/bookings/{b}",
        LinkTarget.BookingCheck when s.BookingPublicId is { } b => $"/bookings/{b}/check",
        LinkTarget.BookingReview when s.BookingPublicId is { } b => $"/bookings/{b}/review",
        LinkTarget.BookingQuotes when s.BookingPublicId is { } b => $"/bookings/{b}/quotes",
        LinkTarget.BookingQuotes or LinkTarget.CustomerRequest when s.JobRequestPublicId is { } r => $"/quotes/{r}",
        LinkTarget.Job when s.BookingPublicId is { } b => $"/work/jobs/{b}",
        LinkTarget.Job or LinkTarget.ProviderRequest when s.JobRequestPublicId is { } r => $"/work/requests/{r}",
        LinkTarget.Case when s.CasePublicId is { } c => $"/cases/{c}",
        LinkTarget.ProviderReviews => "/work/reviews",
        LinkTarget.BookingChat when s.BookingPublicId is { } b => $"/bookings/{b}/chat",
        LinkTarget.JobChat when s.BookingPublicId is { } b => $"/work/jobs/{b}/chat",
        _ => null,
    };

    private sealed record Subject
    {
        public long? BookingId { get; init; }
        public Guid? BookingPublicId { get; init; }
        public Guid? JobRequestPublicId { get; init; }
        public long? JobRequestId { get; init; }
        public long? CaseId { get; init; }
        public Guid? CasePublicId { get; init; }
        public string? CaseNumber { get; init; }
        public long? CaseRaisedByUserId { get; init; }
        public long? CaseAgainstUserId { get; init; }
        public long? CustomerUserId { get; init; }
        public long? ProviderId { get; init; }
        public string CustomerFirstName { get; init; } = "";
        public string ServiceEn { get; init; } = "";
        public string? ServiceNe { get; init; }
        public bool CaseMessageForParties { get; init; } = true;
        public bool IsDispute { get; init; }
    }

    private async Task<Subject?> LoadSubjectAsync(OutboxMessage message, JsonElement payload, CancellationToken ct)
    {
        Booking? booking = null;
        JobRequest? request = null;
        long? providerId = null;
        SupportCase? supportCase = null;
        var forParties = true;

        if (GuidOf(payload, "caseId") is { } caseId)
        {
            supportCase = await db.Set<SupportCase>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == caseId, ct)
                .ConfigureAwait(false);
            if (supportCase is null)
            {
                return null;
            }

            if (message.MessageType == "case.message")
            {
                // The key is "case.message:<first message id>"; staff-only notes tell nobody.
                var messageId = Guid.TryParse(message.IdempotencyKey.Split(':').LastOrDefault(), out var id) ? id : Guid.Empty;
                forParties = await db.Set<CaseMessage>().AsNoTracking()
                    .AnyAsync(m => m.PublicId == messageId && m.Visibility == CaseMessageVisibility.Parties, ct)
                    .ConfigureAwait(false);
            }

            if (supportCase.BookingId is { } caseBookingId)
            {
                booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.Id == caseBookingId, ct)
                    .ConfigureAwait(false);
            }
        }

        if (GuidOf(payload, "quoteId") is { } quoteId)
        {
            var quote = await db.Set<Quote>().AsNoTracking().FirstOrDefaultAsync(q => q.PublicId == quoteId, ct)
                .ConfigureAwait(false);
            if (quote is null)
            {
                return null;
            }

            providerId = quote.ProviderId;
            if (quote.BookingId is { } quoteBookingId)
            {
                booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.Id == quoteBookingId, ct)
                    .ConfigureAwait(false);
            }
            else if (quote.JobRequestId is { } quoteRequestId)
            {
                request = await db.Set<JobRequest>().AsNoTracking().FirstOrDefaultAsync(r => r.Id == quoteRequestId, ct)
                    .ConfigureAwait(false);
            }
        }

        if (booking is null && GuidOf(payload, "bookingId") is { } bookingId)
        {
            booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == bookingId, ct)
                .ConfigureAwait(false);
        }

        if (booking is null && request is null && GuidOf(payload, "jobRequestId") is { } requestId)
        {
            request = await db.Set<JobRequest>().AsNoTracking().FirstOrDefaultAsync(r => r.PublicId == requestId, ct)
                .ConfigureAwait(false);
        }

        if (providerId is null && GuidOf(payload, "offerId") is { } offerId)
        {
            providerId = await db.Set<InspectionOffer>().AsNoTracking().Where(o => o.PublicId == offerId)
                .Select(o => (long?)o.ProviderId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        }

        if (supportCase is not null && booking is null)
        {
            // A support contact is about no booking: only the person who sent it hears about it.
            return new Subject
            {
                CaseId = supportCase.Id,
                CasePublicId = supportCase.PublicId,
                CaseNumber = supportCase.CaseNumber,
                CaseRaisedByUserId = supportCase.RaisedByUserId,
                CaseAgainstUserId = supportCase.AgainstUserId,
                CaseMessageForParties = forParties,
                CustomerUserId = supportCase.RaisedByUserId,
            };
        }

        var customerUserId = booking?.CustomerUserId ?? request?.CustomerUserId;
        var serviceId = booking?.ServiceId ?? request?.ServiceId;
        if (customerUserId is null || serviceId is null)
        {
            return null;
        }

        var service = await db.Set<Service>().AsNoTracking().Where(s => s.Id == serviceId)
            .Select(s => new { s.NameEn, s.NameNe }).FirstAsync(ct).ConfigureAwait(false);
        var customerName = await db.Set<User>().AsNoTracking().Where(u => u.Id == customerUserId)
            .Select(u => u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);

        return new Subject
        {
            BookingId = booking?.Id,
            BookingPublicId = booking?.PublicId,
            JobRequestId = request?.Id,
            JobRequestPublicId = request?.PublicId,
            CaseId = supportCase?.Id,
            CasePublicId = supportCase?.PublicId,
            CaseNumber = supportCase?.CaseNumber,
            CaseRaisedByUserId = supportCase?.RaisedByUserId,
            CaseAgainstUserId = supportCase?.AgainstUserId,
            IsDispute = supportCase?.Type == CaseType.Dispute,
            CaseMessageForParties = forParties,
            CustomerUserId = customerUserId,
            ProviderId = booking?.ProviderId ?? providerId,
            CustomerFirstName = FirstName(customerName),
            ServiceEn = service.NameEn,
            ServiceNe = service.NameNe,
        };
    }

    private async Task<IReadOnlyList<(long UserId, NotificationSide Side)>> RecipientsAsync(Recipients who, Subject s,
        JsonElement payload, CancellationToken ct)
    {
        switch (who)
        {
            case Recipients.Customer:
                return [(s.CustomerUserId!.Value, NotificationSide.Customer)];
            case Recipients.ProviderSide:
                return s.ProviderId is { } p ? await ProviderSideAsync(p, s.BookingId, adminsOnly: false, ct).ConfigureAwait(false) : [];
            case Recipients.ProviderAdmins:
                return s.ProviderId is { } a ? await ProviderSideAsync(a, s.BookingId, adminsOnly: true, ct).ConfigureAwait(false) : [];
            case Recipients.NewMember:
                return LongOf(payload, "memberUserId") is { } member ? [(member, NotificationSide.Provider)] : [];
            case Recipients.PreviousMember:
                return LongOf(payload, "previousMemberUserId") is { } previous ? [(previous, NotificationSide.Provider)] : [];
            case Recipients.RequestProviders:
                if (s.JobRequestId is not { } requestId)
                {
                    return [];
                }

                var providers = await db.Set<JobRequestRecipient>().AsNoTracking()
                    .Where(r => r.JobRequestId == requestId).Select(r => r.ProviderId).ToListAsync(ct).ConfigureAwait(false);
                var all = new List<(long, NotificationSide)>();
                foreach (var provider in providers)
                {
                    all.AddRange(await ProviderSideAsync(provider, null, adminsOnly: true, ct).ConfigureAwait(false));
                }

                return all;
            case Recipients.CaseOtherParty:
            case Recipients.CaseParties:
                return await CasePeopleAsync(who, s, ct).ConfigureAwait(false);
            default:
                return [];
        }
    }

    private async Task<IReadOnlyList<(long, NotificationSide)>> CasePeopleAsync(Recipients who, Subject s,
        CancellationToken ct)
    {
        if (!s.CaseMessageForParties || (who == Recipients.CaseOtherParty && s.IsDispute))
        {
            return []; // staff-only note; a dispute is already announced as booking.disputed
        }

        var people = new List<(long, NotificationSide)>();
        if (s.CaseRaisedByUserId is null)
        {
            // A case the system opened (completion follow-up) is about the customer.
            return s.CaseAgainstUserId is { } customer ? [(customer, NotificationSide.Customer)] : people;
        }

        var raisedByCustomer = s.CaseRaisedByUserId == s.CustomerUserId;
        if (who == Recipients.CaseParties && s.CaseRaisedByUserId is { } raiser)
        {
            people.Add((raiser, raisedByCustomer ? NotificationSide.Customer : NotificationSide.Provider));
        }

        if (s.BookingId is not null && s.CaseRaisedByUserId is not null)
        {
            if (raisedByCustomer && s.ProviderId is { } providerId)
            {
                people.AddRange(await ProviderSideAsync(providerId, s.BookingId, adminsOnly: false, ct).ConfigureAwait(false));
            }
            else if (!raisedByCustomer)
            {
                people.Add((s.CustomerUserId!.Value, NotificationSide.Customer));
            }
        }

        return people;
    }

    /// <summary>The individual worker; or a company's active admins, plus the member who has the job.</summary>
    internal async Task<IReadOnlyList<(long UserId, NotificationSide Side)>> ProviderSideAsync(long providerId, long? bookingId,
        bool adminsOnly, CancellationToken ct)
    {
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == providerId)
            .Select(p => new { p.Type, p.OwnerUserId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (provider is null)
        {
            return [];
        }

        if (provider.Type == ProviderType.Individual)
        {
            return [(provider.OwnerUserId, NotificationSide.Provider)];
        }

        var people = await db.Set<CompanyMember>().AsNoTracking()
            .Where(m => m.CompanyProviderId == providerId && m.Status == MemberStatus.Active
                        && m.MemberRole == MemberRole.CompanyAdmin)
            .Select(m => m.UserId).ToListAsync(ct).ConfigureAwait(false);
        if (!adminsOnly && bookingId is { } id)
        {
            var member = await db.Set<BookingAssignment>().AsNoTracking()
                .Where(a => a.BookingId == id && a.IsActive && a.MemberUserId != null)
                .Select(a => a.MemberUserId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (member is { } m && !people.Contains(m))
            {
                people.Add(m);
            }
        }

        return people.Select(u => (u, NotificationSide.Provider)).ToList();
    }

    /// <summary>
    /// The provider as the customer sees them: an individual's first name or the company's name; for "worker chosen",
    /// the member's first name.
    /// </summary>
    private async Task<string> ProviderNameForCustomerAsync(Recipients who, Subject s, JsonElement payload,
        CancellationToken ct)
    {
        if (who == Recipients.Customer && LongOf(payload, "memberUserId") is { } memberId)
        {
            var memberName = await db.Set<User>().AsNoTracking().Where(u => u.Id == memberId).Select(u => u.FullName)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            return FirstName(memberName);
        }

        if (s.ProviderId is not { } providerId)
        {
            return "";
        }

        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == providerId)
            .Select(p => new { p.Type, p.DisplayName }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return provider is null ? "" : provider.Type == ProviderType.Individual ? FirstName(provider.DisplayName) : provider.DisplayName;
    }

    internal static string FirstName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? "" : fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

    private static Guid? GuidOf(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && Guid.TryParse(value.GetString(), out var id) ? id : null;

    private static long? LongOf(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number) ? number : null;
}
