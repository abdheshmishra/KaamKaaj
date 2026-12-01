using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Provider sign-up (KYC applications) for the applicant: start, read, save steps in any order, submit
/// (API_AUTH_CATALOG_PROVIDERS §6, FR-WRK-001…012, FR-COM-001…016, D-013, D-016, D-025, T-06).
/// First-time rounds write the live rows (not public until approval). Re-review rounds (ID change, an approved company)
/// keep their step data in <see cref="ProviderApplication.DraftJson"/> until an admin approves.
/// </summary>
public sealed partial class ProviderApplications(
    IAppDbContext db, IClock clock, ICurrentUser currentUser, AuditTrail audit, FileService files,
    IUserAccessNotifier accessNotifier, IOptions<TermsOptions> terms)
{
    public const string ApplicationAlreadyOpen = "APPLICATION_ALREADY_OPEN";
    public const string IdentityConflict = "PROVIDER_IDENTITY_CONFLICT";
    public const string ReapplyNotYetAllowed = "REAPPLY_NOT_YET_ALLOWED";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string ApplicationIncomplete = "APPLICATION_INCOMPLETE";
    public const string TermsVersionOutdated = "TERMS_VERSION_OUTDATED";
    public const string CompanyAlreadyRegistered = "COMPANY_ALREADY_REGISTERED";
    public const string RateOutOfRange = "RATE_OUT_OF_RANGE";

    private static readonly ApplicationStatus[] OpenStatuses =
        [ApplicationStatus.Draft, ApplicationStatus.Submitted, ApplicationStatus.UnderReview, ApplicationStatus.ChangesRequested];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ---------- start / read ----------

    public async Task<ApplicationView> StartAsync(ApplicationType type, CancellationToken ct)
    {
        var userId = Me;
        var now = Now;
        var user = await db.Set<User>().FirstAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        var open = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ApplicantUserId == userId && a.Type == type && OpenStatuses.Contains(a.Status))
            .Select(a => (Guid?)a.PublicId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (open is { } openId)
        {
            throw new AppException(ErrorKind.Conflict, ApplicationAlreadyOpen, "You already have an application in progress.")
                .WithDetail("applicationId", openId);
        }

        var membership = await db.Set<CompanyMember>()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct).ConfigureAwait(false);
        var individual = await db.Set<Provider>()
            .FirstOrDefaultAsync(p => p.OwnerUserId == userId && p.Type == ProviderType.Individual, ct).ConfigureAwait(false);
        var worker = await db.Set<WorkerProfile>().AsNoTracking().FirstOrDefaultAsync(w => w.UserId == userId, ct).ConfigureAwait(false);
        var previous = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ApplicantUserId == userId && a.Type == type).OrderByDescending(a => a.Id)
            .Select(a => (long?)a.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);

        var application = new ProviderApplication { Type = type, ApplicantUserId = userId, PreviousApplicationId = previous };
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using IDbContextTransaction? transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(token).ConfigureAwait(false)
                : null;

            switch (type)
            {
                case ApplicationType.Individual:
                    // One identity: not also a company member, not already an active individual worker (D-016).
                    if (membership is not null || (individual is not null && individual.Status is ProviderStatus.Approved or ProviderStatus.Suspended))
                    {
                        throw Conflict(IdentityConflict, "You are already registered as a worker or company member.");
                    }

                    CheckReapply(individual, now);
                    if (individual is null)
                    {
                        individual = new Provider { Type = ProviderType.Individual, OwnerUserId = userId };
                        db.Set<Provider>().Add(individual);
                        await db.SaveChangesAsync(token).ConfigureAwait(false);
                    }

                    individual.Status = ProviderStatus.Draft;
                    application.ProviderId = individual.Id;
                    await GrantRoleAsync(user, RoleId.IndividualWorker, now, token).ConfigureAwait(false);
                    break;

                case ApplicationType.Company:
                    if (individual is not null && individual.Status != ProviderStatus.Rejected)
                    {
                        throw Conflict(IdentityConflict, "You are already registered as an individual worker.");
                    }

                    Provider? company = null;
                    if (membership is not null)
                    {
                        company = await db.Set<Provider>().FirstAsync(p => p.Id == membership.CompanyProviderId, token).ConfigureAwait(false);
                        if (membership.MemberRole != MemberRole.CompanyAdmin || company.OwnerUserId != userId)
                        {
                            throw Conflict(IdentityConflict, "You are a member of another company.");
                        }

                        CheckReapply(company, now);
                        if (company.Status != ProviderStatus.Approved)
                        {
                            company.Status = ProviderStatus.Draft; // an approved company stays bookable during re-review
                        }
                    }
                    else
                    {
                        company = new Provider { Type = ProviderType.Company, OwnerUserId = userId };
                        db.Set<Provider>().Add(company);
                        await db.SaveChangesAsync(token).ConfigureAwait(false);
                        db.Set<CompanyMember>().Add(new CompanyMember
                        {
                            CompanyProviderId = company.Id, UserId = userId, MemberRole = MemberRole.CompanyAdmin,
                            Status = MemberStatus.Active, JoinedAtUtc = now, CanBeAssigned = false,
                        });
                    }

                    application.ProviderId = company.Id;
                    await GrantRoleAsync(user, RoleId.CompanyAdmin, now, token).ConfigureAwait(false);
                    break;

                case ApplicationType.Member:
                    if (membership is null || worker?.IdVerifiedAtUtc is not null)
                    {
                        throw Conflict(IdentityConflict, "This check is for company members whose ID isn't verified yet.");
                    }

                    application.CompanyProviderId = membership.CompanyProviderId;
                    break;

                case ApplicationType.IdChange:
                    if (worker?.IdVerifiedAtUtc is null)
                    {
                        throw Conflict(IdentityConflict, "Only people with a verified ID can request an ID change.");
                    }

                    application.ProviderId = individual?.Id;
                    application.CompanyProviderId = membership?.CompanyProviderId;
                    break;
            }

            db.Set<ProviderApplication>().Add(application);
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            accessNotifier.Changed(user.PublicId);
            return await ViewAsync(application, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public async Task<MyApplications> MineAsync(CancellationToken ct)
    {
        var userId = Me;
        var rows = await (from a in db.Set<ProviderApplication>().AsNoTracking()
                          join p in db.Set<Provider>().AsNoTracking() on a.ProviderId equals p.Id into providers
                          from p in providers.DefaultIfEmpty()
                          where a.ApplicantUserId == userId
                          orderby a.Id descending
                          select new { a, p }).ToListAsync(ct).ConfigureAwait(false);
        var latest = rows.GroupBy(x => x.a.Type).Select(g => g.First())
            .Select(x => new ApplicationSummary(x.a.PublicId, x.a.Type, x.a.Status, x.a.CurrentStep, x.a.SubmittedAtUtc,
                x.a.Status == ApplicationStatus.Rejected ? x.p?.ReapplyAllowedAfterUtc : null)).ToList();
        // Invitations arrive with the company step (3.5).
        return new MyApplications(latest, PendingInvitation: null);
    }

    public async Task<ApplicationView> GetAsync(Guid applicationId, CancellationToken ct) =>
        await ViewAsync(await FindOwnAsync(applicationId, ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    // ---------- helpers shared by the step and submit code ----------

    private long Me => currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    private DateTime Now => clock.UtcNow.UtcDateTime;

    /// <summary>Today in Kathmandu (UTC+5:45), for the 18+ rule.</summary>
    private DateOnly TodayInNepal => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddMinutes(345));

    private async Task<ProviderApplication> FindOwnAsync(Guid applicationId, CancellationToken ct) =>
        await db.Set<ProviderApplication>().FirstOrDefaultAsync(a => a.PublicId == applicationId && a.ApplicantUserId == Me, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound(); // another person's application looks like it doesn't exist

    private static void CheckReapply(Provider? provider, DateTime now)
    {
        if (provider is { Status: ProviderStatus.Rejected, ReapplyAllowedAfterUtc: { } allowed } && allowed > now)
        {
            throw new AppException(ErrorKind.Conflict, ReapplyNotYetAllowed, "You can apply again after the waiting period.")
                .WithDetail("reapplyAllowedFromUtc", allowed);
        }
    }

    private async Task GrantRoleAsync(User user, RoleId role, DateTime now, CancellationToken ct)
    {
        var existing = await db.Set<UserRole>().FirstOrDefaultAsync(r => r.UserId == user.Id && r.RoleId == role, ct).ConfigureAwait(false);
        if (existing is null)
        {
            db.Set<UserRole>().Add(new UserRole { UserId = user.Id, RoleId = role, GrantedAtUtc = now });
        }
        else if (existing.RevokedAtUtc is not null)
        {
            existing.RevokedAtUtc = null;
            existing.GrantedAtUtc = now;
        }
    }

    private static AppException Conflict(string code, string message) => new(ErrorKind.Conflict, code, message);

    private static AppException Field(string field, string code, string message = "Please check the highlighted fields.") =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message, new Dictionary<string, string[]> { [field] = [code] });

    /// <summary>"Hari Prasad Thapa" → "Hari T." (D-026).</summary>
    internal static string PublicName(string legalFullName)
    {
        var parts = legalFullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "",
            1 => parts[0],
            _ => parts[0] + " " + char.ToUpperInvariant(parts[^1][0]) + ".",
        };
    }

    internal static DraftData Draft(ProviderApplication a) =>
        a.DraftJson is null ? new DraftData() : JsonSerializer.Deserialize<DraftData>(a.DraftJson, Json) ?? new DraftData();

    private static void SaveDraft(ProviderApplication a, DraftData draft) => a.DraftJson = JsonSerializer.Serialize(draft, Json);

    private async Task<bool> IsReReviewAsync(ProviderApplication a, CancellationToken ct) =>
        a.Type == ApplicationType.IdChange
        || (a.Type == ApplicationType.Company && a.ProviderId is { } pid
            && await db.Set<Provider>().AnyAsync(p => p.Id == pid && p.ApprovedAtUtc != null, ct).ConfigureAwait(false));

    internal static string[] StepsFor(ApplicationType type) => type switch
    {
        ApplicationType.Individual => [Steps.Personal, Steps.Documents, Steps.Services, Steps.Rates, Steps.Areas, Steps.Availability],
        ApplicationType.Company => [Steps.Company, Steps.CompanyDocuments, Steps.Services, Steps.Rates, Steps.Areas, Steps.Availability],
        _ => [Steps.Personal, Steps.Documents],
    };

    internal static class Steps
    {
        public const string Personal = "personal";
        public const string Documents = "documents";
        public const string Services = "services";
        public const string Rates = "rates";
        public const string Areas = "areas";
        public const string Availability = "availability";
        public const string Company = "company";
        public const string CompanyDocuments = "company-documents";
    }

    /// <summary>Step values kept in DraftJson (re-review rounds; and the experience years until submit).</summary>
    internal sealed class DraftData
    {
        public DraftPersonal? Personal { get; set; }
        public List<Guid>? ServiceIds { get; set; }
        public int? ExperienceYears { get; set; }
        public Dictionary<Guid, decimal>? Rates { get; set; }
        public List<int>? WardIds { get; set; }
        public List<DayView>? Weekly { get; set; }
        public DraftCompany? Company { get; set; }
    }

    internal sealed record DraftPersonal(string LegalFullName, DateOnly DateOfBirth, string? Gender, long? PhotoFileId, string AddressText,
        int? HomeWardId, string EmergencyContactName, string EmergencyContactPhone, string? EmergencyContactRelation);

    internal sealed record DraftCompany(string LegalName, string TradeName, string RegistrationNo, string PanVatNo, string OfficeAddressText,
        int? OfficeWardId, string ContactPhone, string? Email, string RepresentativeTitle, long? LogoFileId);

    internal static readonly KycDocumentType[] IdTypes =
        [KycDocumentType.CitizenshipFront, KycDocumentType.CitizenshipBack, KycDocumentType.NationalIdFront, KycDocumentType.NationalIdBack, KycDocumentType.Selfie];

    internal static readonly KycDocumentType[] CompanyDocTypes =
        [KycDocumentType.CompanyRegistration, KycDocumentType.PanVatCertificate, KycDocumentType.AuthorityLetter];

    private static readonly KycDocumentType[] EvidenceTypes = [KycDocumentType.SkillCertificate, KycDocumentType.PastWorkPhoto];

    internal static bool IsFixedPrice(BookingMode mode) => mode is BookingMode.FixedPrice or BookingMode.Both;

    private async Task<Ward?> WardAsync(int id, CancellationToken ct) =>
        await db.Set<Ward>().AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct).ConfigureAwait(false);

    private FileLink? LinkFor(long? fileId, Dictionary<long, StoredFile> filesById) =>
        fileId is { } id && filesById.TryGetValue(id, out var f) && f.ScanStatus == FileScanStatus.Clean ? files.Link(f) : null;
}
