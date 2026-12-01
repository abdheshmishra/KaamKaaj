using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>The verification staff's queue and search of submitted applications.</summary>
public sealed class KycReviewQueueService(IAppDbContext db)
{
    private const int MaxRangeDays = 366;

    /// <summary>Applications by type, status and submit date. By default: those waiting for or under review.</summary>
    public async Task<KycQueue> QueueAsync(KycQueueQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.From is { } first
            && query.To is { } last
            && (first > last || last.DayNumber - first.DayNumber > MaxRangeDays))
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.DateRangeInvalid,
                "Choose a date range of at most 366 days, start before end.");
        }

        var statuses = query.Statuses ?? [ApplicationStatus.Submitted, ApplicationStatus.UnderReview];
        var rows = Filter(Rows(), query.Types, statuses);
        if (query.From is { } from)
        {
            var start = NepalCalendar.StartOfDayUtc(from);
            rows = rows.Where(x => x.Application.SubmittedAt >= start);
        }

        if (query.To is { } to)
        {
            var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
            rows = rows.Where(x => x.Application.SubmittedAt < end);
        }

        if (query.Rereview is { } rereview)
        {
            rows = rows.Where(x => (x.Application.Type == ApplicationType.IdChange
                                    || (x.Application.Type == ApplicationType.Company && x.Provider!.ApprovedAt != null))
                                   == rereview);
        }

        if (query.IdChanged == true)
        {
            rows = rows.Where(x => x.Application.Type == ApplicationType.IdChange && x.PendingIdChange == true);
        }

        return await PageAsync(rows, query.Page, query.PageSize, query.Descending, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Free-text search over name, last digits of the phone, application reference, registration number and trade
    /// name. The text arrives in the request body, never in the URL.
    /// </summary>
    public async Task<KycQueue> SearchAsync(KycSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = request.Q!.Trim();
        var rows = Filter(Rows(), request.Filters?.Type, request.Filters?.Status);
        rows = rows.Where(x => (x.WorkerName != null && x.WorkerName.Contains(text))
                               || (x.Applicant.FullName != null && x.Applicant.FullName.Contains(text))
                               || (x.Applicant.PhoneNumber != null && x.Applicant.PhoneNumber.EndsWith(text))
                               || x.Application.PublicId.ToString().StartsWith(text)
                               || (x.RegistrationNo != null && x.RegistrationNo.Contains(text))
                               || (x.OwnTradeName != null && x.OwnTradeName.Contains(text)));
        return await PageAsync(rows, request.Page ?? 1, request.PageSize ?? 20, descending: false, ct)
            .ConfigureAwait(false);
    }

    /// <summary>All submitted applications with the facts the queue shows, as one database query.</summary>
    private IQueryable<QueueRow> Rows() =>
        from application in db.Set<ProviderApplication>().AsNoTracking()
        join applicant in db.Set<User>().AsNoTracking() on application.ApplicantUserId equals applicant.Id
        join worker in db.Set<WorkerProfile>().AsNoTracking()
            on application.ApplicantUserId equals worker.UserId into workers
        from worker in workers.DefaultIfEmpty()
        join provider in db.Set<Provider>().AsNoTracking() on application.ProviderId equals provider.Id into providers
        from provider in providers.DefaultIfEmpty()
        join ownCompany in db.Set<CompanyProfile>().AsNoTracking()
            on application.ProviderId equals ownCompany.ProviderId into ownCompanies
        from ownCompany in ownCompanies.DefaultIfEmpty()
        join memberCompany in db.Set<CompanyProfile>().AsNoTracking()
            on application.CompanyProviderId equals memberCompany.ProviderId into memberCompanies
        from memberCompany in memberCompanies.DefaultIfEmpty()
        join reviewer in db.Set<User>().AsNoTracking() on application.ReviewedByUserId equals reviewer.Id into reviewers
        from reviewer in reviewers.DefaultIfEmpty()
        where application.Status != ApplicationStatus.Draft
        select new QueueRow
        {
            Application = application,
            Applicant = applicant,
            WorkerName = worker == null ? null : worker.LegalFullName,
            PendingIdChange = worker == null ? null : worker.IdChangePendingReview,
            Provider = provider,
            OwnTradeName = ownCompany == null ? null : ownCompany.TradeName,
            MemberCompanyTradeName = memberCompany == null ? null : memberCompany.TradeName,
            RegistrationNo = ownCompany == null ? null : ownCompany.RegistrationNo,
            ReviewerName = reviewer == null ? null : reviewer.FullName,
            DocumentCount = db.Set<KycDocument>().Count(d => d.ApplicationId == application.Id && d.IsActive),
        };

    private static IQueryable<QueueRow> Filter(IQueryable<QueueRow> rows, IReadOnlyList<ApplicationType>? types,
        IReadOnlyList<ApplicationStatus>? statuses)
    {
        if (types is { Count: > 0 })
        {
            rows = rows.Where(x => types.Contains(x.Application.Type));
        }

        if (statuses is { Count: > 0 })
        {
            rows = rows.Where(x => statuses.Contains(x.Application.Status));
        }

        return rows;
    }

    private async Task<KycQueue> PageAsync(IQueryable<QueueRow> rows, int page, int pageSize, bool descending,
        CancellationToken ct)
    {
        var total = await rows.CountAsync(ct).ConfigureAwait(false);
        var ordered = descending
            ? rows.OrderByDescending(x => x.Application.SubmittedAt).ThenByDescending(x => x.Application.Id)
            : rows.OrderBy(x => x.Application.SubmittedAt).ThenBy(x => x.Application.Id);
        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        var companyAdminIds = await CompanyAdminsAmongAsync(items, ct).ConfigureAwait(false);
        return new KycQueue(items.Select(row => ToItem(row, companyAdminIds)).ToList(), page, pageSize, total);
    }

    /// <summary>
    /// Applicants of member ID checks on this page who are company admins (shown with their own label).
    /// </summary>
    private Task<List<long>> CompanyAdminsAmongAsync(List<QueueRow> items, CancellationToken ct)
    {
        var memberApplicantIds = items
            .Where(x => x.Application.Type == ApplicationType.Member)
            .Select(x => x.Application.ApplicantUserId)
            .ToList();
        return db.Set<CompanyMember>().AsNoTracking()
            .Where(m => memberApplicantIds.Contains(m.UserId)
                        && m.Status == MemberStatus.Active
                        && m.MemberRole == MemberRole.CompanyAdmin)
            .Select(m => m.UserId)
            .ToListAsync(ct);
    }

    private static KycQueueItem ToItem(QueueRow row, List<long> companyAdminIds)
    {
        var application = row.Application;
        var isCompanyAdminIdCheck = application.Type == ApplicationType.Member
                                    && companyAdminIds.Contains(application.ApplicantUserId);
        var applicantName = application.Type == ApplicationType.Company
            ? row.Applicant.FullName
            : row.WorkerName ?? row.Applicant.FullName;
        var isRereview = application.Type == ApplicationType.IdChange
                         || (application.Type == ApplicationType.Company && row.Provider?.ApprovedAt != null);
        // For an ID change: still bookable unless a new ID document is waiting for review.
        bool? bookable = application.Type == ApplicationType.IdChange ? row.PendingIdChange != true : null;
        return new KycQueueItem(application.PublicId, application.Type, isCompanyAdminIdCheck, applicantName,
            row.OwnTradeName ?? row.MemberCompanyTradeName, PhoneMask.Mask(row.Applicant.PhoneNumber), application.Status,
            application.SubmittedAt, isRereview, bookable, row.ReviewerName, row.DocumentCount);
    }

    /// <summary>
    /// One queue row. Uses property initialisers (not a constructor) so the database can filter and sort on it.
    /// </summary>
    private sealed class QueueRow
    {
        public required ProviderApplication Application { get; init; }

        public required User Applicant { get; init; }

        public string? WorkerName { get; init; }

        public bool? PendingIdChange { get; init; }

        public Provider? Provider { get; init; }

        public string? OwnTradeName { get; init; }

        public string? MemberCompanyTradeName { get; init; }

        public string? RegistrationNo { get; init; }

        public string? ReviewerName { get; init; }

        public int DocumentCount { get; init; }
    }
}
