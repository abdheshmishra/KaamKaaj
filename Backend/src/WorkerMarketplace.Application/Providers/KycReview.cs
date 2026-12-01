using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Provider settings. Section "Providers".</summary>
public sealed class ProviderOptions
{
    public const string Section = "Providers";

    /// <summary>Days a rejected applicant waits before applying again (provider.reapply-days, UX-27).</summary>
    public int ReapplyDays { get; set; } = 30;
}

/// <summary>
/// Verification staff: queue, detail, start review, checks, approve / reject / request changes, skill badges
/// (API_PAYMENTS_ADMIN_SUPPORT §5, FR-ADM-002, FR-TRS-001, D-013, D-025). Flow: Submitted → UnderReview → decision.
/// </summary>
public sealed partial class KycReview(
    IAppDbContext db, IClock clock, ICurrentUser currentUser, AuditTrail audit, ProviderApplications applications,
    IUserAccessNotifier accessNotifier, IOptions<ProviderOptions> options)
{
    public const string DocumentsMissing = "KYC_DOCUMENTS_MISSING";
    public const string ApplicantUnder18 = "APPLICANT_UNDER_18";
    public const string DateRangeInvalid = "DATE_RANGE_INVALID";

    // ---------- queue ----------

    /// <summary>One queue row; property initialisers (not a constructor) so the database can filter and sort on it.</summary>
    private sealed class Row
    {
        public required ProviderApplication A { get; init; }
        public required User U { get; init; }
        public string? WorkerName { get; init; }
        public bool? PendingIdChange { get; init; }
        public Provider? P { get; init; }
        public string? OwnTrade { get; init; }
        public string? MemberTrade { get; init; }
        public string? RegistrationNo { get; init; }
        public string? Reviewer { get; init; }
        public int Docs { get; init; }
    }

    private IQueryable<Row> Rows() =>
        from a in db.Set<ProviderApplication>().AsNoTracking()
        join u in db.Set<User>().AsNoTracking() on a.ApplicantUserId equals u.Id
        join w in db.Set<WorkerProfile>().AsNoTracking() on a.ApplicantUserId equals w.UserId into ws
        from w in ws.DefaultIfEmpty()
        join p in db.Set<Provider>().AsNoTracking() on a.ProviderId equals p.Id into ps
        from p in ps.DefaultIfEmpty()
        join own in db.Set<CompanyProfile>().AsNoTracking() on a.ProviderId equals own.ProviderId into owns
        from own in owns.DefaultIfEmpty()
        join mem in db.Set<CompanyProfile>().AsNoTracking() on a.CompanyProviderId equals mem.ProviderId into mems
        from mem in mems.DefaultIfEmpty()
        join r in db.Set<User>().AsNoTracking() on a.ReviewedByUserId equals r.Id into rs
        from r in rs.DefaultIfEmpty()
        where a.Status != ApplicationStatus.Draft
        select new Row
        {
            A = a, U = u, WorkerName = w == null ? null : w.LegalFullName,
            PendingIdChange = w == null ? null : w.IdDocumentChangedPendingReview, P = p,
            OwnTrade = own == null ? null : own.TradeName, MemberTrade = mem == null ? null : mem.TradeName,
            RegistrationNo = own == null ? null : own.RegistrationNo, Reviewer = r == null ? null : r.FullName,
            Docs = db.Set<KycDocument>().Count(d => d.ApplicationId == a.Id && d.IsActive),
        };

    public async Task<KycQueue> QueueAsync(KycQueueQuery q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q);
        if (q.From is { } f && q.To is { } t && (f > t || t.DayNumber - f.DayNumber > 366))
        {
            throw new AppException(ErrorKind.BusinessRule, DateRangeInvalid, "Choose a date range of at most 366 days, start before end.");
        }

        var rows = Filter(Rows(), q.Types, q.Statuses ?? [ApplicationStatus.Submitted, ApplicationStatus.UnderReview]);
        if (q.From is { } from)
        {
            var start = ToUtc(from);
            rows = rows.Where(x => x.A.SubmittedAtUtc >= start);
        }

        if (q.To is { } to)
        {
            var end = ToUtc(to.AddDays(1));
            rows = rows.Where(x => x.A.SubmittedAtUtc < end);
        }

        if (q.Rereview is { } rereview)
        {
            rows = rows.Where(x => (x.A.Type == ApplicationType.IdChange || (x.A.Type == ApplicationType.Company && x.P!.ApprovedAtUtc != null)) == rereview);
        }

        if (q.IdChanged == true)
        {
            rows = rows.Where(x => x.A.Type == ApplicationType.IdChange && x.PendingIdChange == true);
        }

        return await PageAsync(rows, q.Page, q.PageSize, q.Descending, ct).ConfigureAwait(false);
    }

    /// <summary>Free-text search (POST body, never in the URL): name, phone last digits, application reference, registration no.</summary>
    public async Task<KycQueue> SearchAsync(KycSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = request.Q!.Trim();
        var rows = Filter(Rows(), request.Filters?.Type, request.Filters?.Status);
        rows = rows.Where(x => (x.WorkerName != null && x.WorkerName.Contains(text)) || (x.U.FullName != null && x.U.FullName.Contains(text))
                               || (x.U.PhoneNumber != null && x.U.PhoneNumber.EndsWith(text)) || x.A.PublicId.ToString().StartsWith(text)
                               || (x.RegistrationNo != null && x.RegistrationNo.Contains(text)) || (x.OwnTrade != null && x.OwnTrade.Contains(text)));
        return await PageAsync(rows, request.Page ?? 1, request.PageSize ?? 20, false, ct).ConfigureAwait(false);
    }

    private static IQueryable<Row> Filter(IQueryable<Row> rows, IReadOnlyList<ApplicationType>? types, IReadOnlyList<ApplicationStatus>? statuses)
    {
        if (types is { Count: > 0 })
        {
            rows = rows.Where(x => types.Contains(x.A.Type));
        }

        if (statuses is { Count: > 0 })
        {
            rows = rows.Where(x => statuses.Contains(x.A.Status));
        }

        return rows;
    }

    private async Task<KycQueue> PageAsync(IQueryable<Row> rows, int page, int pageSize, bool descending, CancellationToken ct)
    {
        var total = await rows.CountAsync(ct).ConfigureAwait(false);
        var ordered = descending ? rows.OrderByDescending(x => x.A.SubmittedAtUtc).ThenByDescending(x => x.A.Id)
            : rows.OrderBy(x => x.A.SubmittedAtUtc).ThenBy(x => x.A.Id);
        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct).ConfigureAwait(false);

        var memberApplicants = items.Where(x => x.A.Type == ApplicationType.Member).Select(x => x.A.ApplicantUserId).ToList();
        var adminChecks = await db.Set<CompanyMember>().AsNoTracking()
            .Where(m => memberApplicants.Contains(m.UserId) && m.Status == MemberStatus.Active && m.MemberRole == MemberRole.CompanyAdmin)
            .Select(m => m.UserId).ToListAsync(ct).ConfigureAwait(false);

        return new KycQueue(items.Select(x => new KycQueueItem(x.A.PublicId, x.A.Type,
            x.A.Type == ApplicationType.Member && adminChecks.Contains(x.A.ApplicantUserId),
            x.A.Type == ApplicationType.Company ? x.U.FullName : x.WorkerName ?? x.U.FullName,
            x.OwnTrade ?? x.MemberTrade, MaskPhone(x.U.PhoneNumber), x.A.Status, x.A.SubmittedAtUtc,
            x.A.Type == ApplicationType.IdChange || (x.A.Type == ApplicationType.Company && x.P?.ApprovedAtUtc != null),
            x.A.Type == ApplicationType.IdChange ? x.PendingIdChange != true : null, x.Reviewer, x.Docs)).ToList(),
            page, pageSize, total);
    }

    // ---------- detail ----------

    /// <summary>Full application for review. Opening it is audited (personal data viewed).</summary>
    public async Task<KycDetail> DetailAsync(Guid applicationId, CancellationToken ct)
    {
        var a = await FindAsync(applicationId, ct).ConfigureAwait(false);
        var detail = await BuildDetailAsync(a, ct).ConfigureAwait(false);
        audit.Add("kyc.view", "ProviderApplication", a.PublicId.ToString(), Me, Actor);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return detail;
    }

    private async Task<KycDetail> BuildDetailAsync(ProviderApplication a, CancellationToken ct)
    {
        var s = await applications.SnapshotAsync(a, ct).ConfigureAwait(false);
        var user = await db.Set<User>().AsNoTracking().FirstAsync(u => u.Id == a.ApplicantUserId, ct).ConfigureAwait(false);
        var reviewer = a.ReviewedByUserId is { } rid
            ? await db.Set<User>().AsNoTracking().Where(u => u.Id == rid).Select(u => new PersonRef(u.PublicId, u.FullName)).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

        KycApplicant? applicant = null;
        if (s.Personal is { } p)
        {
            var age = Age(p.DateOfBirth);
            applicant = new KycApplicant(p.LegalFullName, p.DateOfBirth, age, age < 18, p.AddressText, MaskPhone(p.EmergencyContactPhone),
                MaskPhone(user.PhoneNumber), user.PhoneVerifiedAtUtc is not null);
        }

        var fileIds = s.Documents.Select(d => d.FileId).ToList();
        var files = await db.Set<StoredFile>().AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct).ConfigureAwait(false);
        var wards = await (from w in db.Set<Ward>().AsNoTracking()
                           join m in db.Set<Municipality>().AsNoTracking() on w.MunicipalityId equals m.Id
                           where s.WardIds.Contains(w.Id)
                           select new { m.NameEn, w.WardNo }).ToListAsync(ct).ConfigureAwait(false);
        var checks = await (from c in db.Set<ApplicationCheck>().AsNoTracking()
                            join u in db.Set<User>().AsNoTracking() on c.CheckedByUserId equals u.Id
                            where c.ApplicationId == a.Id
                            orderby c.Id
                            select new KycCheckItem(c.CheckCode, c.Passed, u.FullName, c.CheckedAtUtc, c.Note)).ToListAsync(ct).ConfigureAwait(false);
        var skillBadges = s.Provider is null ? [] : await (from b in db.Set<ProviderBadge>().AsNoTracking()
                                                          join c in db.Set<ServiceCategory>().AsNoTracking() on b.CategoryId equals c.Id
                                                          where b.ProviderId == s.Provider.Id && b.Badge == BadgeType.SkillChecked && b.RevokedAtUtc == null
                                                          select c.NameEn).ToListAsync(ct).ConfigureAwait(false);

        var history = new List<HistoryEntry>();
        if (a.SubmittedAtUtc is { } submitted)
        {
            history.Add(new HistoryEntry("Submitted", submitted));
        }

        if (a.ReviewStartedAtUtc is { } started)
        {
            history.Add(new HistoryEntry("UnderReview", started));
        }

        if (a.ReviewedAtUtc is { } reviewed && a.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected or ApplicationStatus.ChangesRequested)
        {
            history.Add(new HistoryEntry(a.Status.ToString(), reviewed));
        }

        return new KycDetail(a.PublicId, a.Type, a.Status, reviewer, applicant,
            s.Company is { } c2 ? new KycCompany(c2.LegalName, c2.TradeName, c2.RegistrationNo, c2.PanVatNo, c2.OfficeAddressText, c2.ContactPhone, c2.Email, c2.RepresentativeTitle) : null,
            s.Documents.Where(d => files.ContainsKey(d.FileId)).Select(d => new KycDocumentItem(files[d.FileId].PublicId, d.DocumentType,
                files[d.FileId].CreatedAtUtc, files[d.FileId].ContentType, files[d.FileId].SizeBytes, d.ReviewStatus)).ToList(),
            MissingSlots(a.Type, s.Documents),
            s.Services.Select(x => new KycServiceItem(x.NameEn, s.Rates.TryGetValue(x.Id, out var r) ? r.Rate : null, x.MinPrice, x.MaxPrice)).ToList(),
            wards.Select(w => $"{w.NameEn}, Ward {w.WardNo}").ToList(),
            checks, skillBadges, s.IsReReview ? await DiffAsync(a, s, ct).ConfigureAwait(false) : null, history,
            AllowedActions(a.Status), Concurrency.ETag(a.RowVersion));
    }

    /// <summary>What a re-review round would change compared with the live, verified data.</summary>
    private async Task<List<DiffItem>> DiffAsync(ProviderApplication a, ProviderApplications.Snapshot s, CancellationToken ct)
    {
        var diff = new List<DiffItem>();
        var draft = ProviderApplications.Draft(a);
        if (draft.Personal is { } np && await db.Set<WorkerProfile>().AsNoTracking().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId, ct).ConfigureAwait(false) is { } live)
        {
            Add(diff, "legalFullName", live.LegalFullName, np.LegalFullName);
            Add(diff, "dateOfBirth", live.DateOfBirth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), np.DateOfBirth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            Add(diff, "addressText", live.AddressText, np.AddressText);
        }

        if (draft.Company is { } nc && s.Provider is { } provider
            && await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct).ConfigureAwait(false) is { } lc)
        {
            Add(diff, "legalName", lc.LegalName, nc.LegalName);
            Add(diff, "tradeName", lc.TradeName, nc.TradeName);
            Add(diff, "registrationNo", lc.RegistrationNo, nc.RegistrationNo);
            Add(diff, "panVatNo", lc.PanVatNo, nc.PanVatNo);
            Add(diff, "officeAddressText", lc.OfficeAddressText, nc.OfficeAddressText);
        }

        if (s.Documents.Any(d => ProviderApplications.IdTypes.Contains(d.DocumentType)))
        {
            diff.Add(new DiffItem("idDocuments", "verified documents", "new documents uploaded"));
        }

        return diff;
    }

    private static void Add(List<DiffItem> diff, string field, string? from, string? to)
    {
        if (!string.Equals(from, to, StringComparison.Ordinal))
        {
            diff.Add(new DiffItem(field, from, to));
        }
    }

    /// <summary>Required D-013 document slots that are missing on this round.</summary>
    internal static List<string> MissingSlots(ApplicationType type, IReadOnlyCollection<KycDocument> documents)
    {
        bool Has(KycDocumentType t) => documents.Any(d => d.DocumentType == t);
        if (type == ApplicationType.Company)
        {
            return ProviderApplications.CompanyDocTypes.Where(t => !Has(t)).Select(t => t.ToString()).ToList();
        }

        var nationalId = Has(KycDocumentType.NationalIdFront) || Has(KycDocumentType.NationalIdBack);
        KycDocumentType[] required = nationalId
            ? [KycDocumentType.NationalIdFront, KycDocumentType.NationalIdBack, KycDocumentType.Selfie]
            : [KycDocumentType.CitizenshipFront, KycDocumentType.CitizenshipBack, KycDocumentType.Selfie];
        return required.Where(t => !Has(t)).Select(t => t.ToString()).ToList();
    }

    private static List<string> AllowedActions(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Submitted => ["startReview"],
        ApplicationStatus.UnderReview => ["approve", "requestChanges", "reject", "recordCheck"],
        _ => [],
    };

    // ---------- helpers ----------

    private long Me => currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    private string Actor => currentUser.Role ?? "Staff";

    private DateTime Now => clock.UtcNow.UtcDateTime;

    private DateOnly TodayInNepal => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddMinutes(345));

    private int Age(DateOnly dob)
    {
        var today = TodayInNepal;
        var age = today.Year - dob.Year;
        return dob.AddYears(age) > today ? age - 1 : age;
    }

    /// <summary>Start of a Kathmandu local date, as UTC.</summary>
    private static DateTime ToUtc(DateOnly nepalDate) =>
        DateTime.SpecifyKind(nepalDate.ToDateTime(TimeOnly.MinValue).AddMinutes(-345), DateTimeKind.Utc);

    /// <summary>+9779812345123 → "98XX-XXX-123".</summary>
    internal static string? MaskPhone(string? e164) =>
        e164 is { Length: 14 } ? $"{e164[4..6]}XX-XXX-{e164[^3..]}" : null;

    private async Task<ProviderApplication> FindAsync(Guid applicationId, CancellationToken ct) =>
        await db.Set<ProviderApplication>().FirstOrDefaultAsync(a => a.PublicId == applicationId && a.Status != ApplicationStatus.Draft, ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();

    private static AppException WrongState(ProviderApplication a, string? reviewer = null) =>
        new AppException(ErrorKind.Conflict, ProviderApplications.InvalidStateTransition, "This application is not in the right state for that.")
            .WithDetail("currentStatus", a.Status.ToString()).WithDetail("reviewer", reviewer);

    private async Task<IDbContextTransaction?> BeginAsync(CancellationToken ct) =>
        db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false) : null;
}
