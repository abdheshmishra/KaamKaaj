using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Operations;

public sealed record AdminAreaItem(string Type, int Id, string Name, bool IsEnabled, int WardsEnabled, int WardsTotal,
    int ApprovedProvidersCovering, int OpenBookings);

public sealed record AdminAreaList(IReadOnlyList<AdminAreaItem> Items);

/// <summary>POST /admin/areas/disable and /enable: wards, or every ward of one municipality.</summary>
public sealed record AdminAreaChangeRequest(IReadOnlyList<int>? WardIds, int? MunicipalityId, ReasonBlock? Reason);

public sealed record AdminAreaQuery(string? ParentType, int? ParentId, string? Q);

public sealed record AreasDisabled(int Disabled, int ActiveBookingsContinuing, AdminDrillDown BookingsDrillDown);

public sealed record AreasEnabled(int Enabled);

public sealed record AdminDrillDown(string Resource, string Query);

public sealed record AdminReasonItem(string ListCode, string Code, string LabelEn, string? LabelNe, bool RequiresText,
    bool? IsCustomerCaused, bool IsActive, int SortOrder, string Etag);

public sealed record AdminReasonList(IReadOnlyList<AdminReasonItem> Items);

/// <summary>One active reason as the staff dialogs show it.</summary>
public sealed record StaffReasonOption(string Code, string LabelEn, bool RequiresText, bool? IsCustomerCaused);

public sealed record StaffReasonList(string ListCode, IReadOnlyList<StaffReasonOption> Items);

public sealed record AdminReasonCreateRequest(string? ListCode, string? Code, string? LabelEn, string? LabelNe,
    bool? RequiresText, bool? IsCustomerCaused, int? SortOrder);

public sealed record AdminReasonUpdateRequest(string? LabelEn, string? LabelNe, bool? RequiresText,
    bool? IsCustomerCaused, bool? IsActive, int? SortOrder);

/// <summary>
/// Service areas and reason lists on the settings page (API §14, step 10.5, D-119). Disabling a ward stops new
/// addresses and bookings there (checked where they are made); bookings already made carry on and their customers are
/// told. Reason codes never change once made — history refers to them — only labels, order and whether they are
/// offered.
/// </summary>
public sealed class AreasAndReasonsService(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    internal static readonly BookingStatus[] Active =
    [
        BookingStatus.Requested, BookingStatus.Assigned, BookingStatus.Accepted, BookingStatus.WorkerEnRoute,
        BookingStatus.Arrived, BookingStatus.Inspection, BookingStatus.QuotationPending, BookingStatus.QuotationApproved,
        BookingStatus.InProgress, BookingStatus.WorkSubmitted, BookingStatus.Disputed,
    ];

    // ---------- areas ----------

    /// <summary>Districts (no parent), a district's municipalities, or a municipality's wards; with counts.</summary>
    public async Task<AdminAreaList> AreasAsync(AdminAreaQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var wards = db.Set<Ward>().AsNoTracking();
        var q = query.Q?.Trim();
        switch (query.ParentType)
        {
            case "Municipality":
            {
                var municipality = await db.Set<Municipality>().AsNoTracking().FirstOrDefaultAsync(m => m.Id == query.ParentId, ct)
                                       .ConfigureAwait(false)
                                   ?? throw AppException.NotFound();
                var rows = await wards.Where(w => w.MunicipalityId == municipality.Id).OrderBy(w => w.WardNo)
                    .Select(w => new
                    {
                        w.Id, w.WardNo, w.IsEnabled,
                        Providers = db.Set<ProviderServiceArea>().Where(a => a.WardId == w.Id && a.IsActive)
                            .Select(a => a.ProviderId).Distinct()
                            .Count(id => db.Set<Provider>().Any(p => p.Id == id && p.Status == ProviderStatus.Approved)),
                        Open = db.Set<Booking>().Count(b => b.WardId == w.Id && Active.Contains(b.Status)),
                    }).ToListAsync(ct).ConfigureAwait(false);
                return new AdminAreaList(rows.Select(r => new AdminAreaItem("Ward", r.Id,
                    $"{municipality.NameEn}, Ward {r.WardNo.ToString(CultureInfo.InvariantCulture)}", r.IsEnabled,
                    r.IsEnabled ? 1 : 0, 1, r.Providers, r.Open)).ToList());
            }

            case "District":
            {
                if (!await db.Set<District>().AnyAsync(d => d.Id == query.ParentId, ct).ConfigureAwait(false))
                {
                    throw AppException.NotFound();
                }

                var municipalities = db.Set<Municipality>().AsNoTracking().Where(m => m.DistrictId == query.ParentId);
                if (!string.IsNullOrEmpty(q))
                {
                    municipalities = municipalities.Where(m => m.NameEn.Contains(q) || m.NameNe.Contains(q));
                }

                var rows = await municipalities.OrderBy(m => m.NameEn).Select(m => new
                {
                    m.Id, m.NameEn,
                    Enabled = wards.Count(w => w.MunicipalityId == m.Id && w.IsEnabled),
                    Total = wards.Count(w => w.MunicipalityId == m.Id),
                    Providers = db.Set<ProviderServiceArea>()
                        .Where(a => a.IsActive && wards.Any(w => w.Id == a.WardId && w.MunicipalityId == m.Id))
                        .Select(a => a.ProviderId).Distinct()
                        .Count(id => db.Set<Provider>().Any(p => p.Id == id && p.Status == ProviderStatus.Approved)),
                    Open = db.Set<Booking>().Count(b => Active.Contains(b.Status)
                                                         && wards.Any(w => w.Id == b.WardId && w.MunicipalityId == m.Id)),
                }).ToListAsync(ct).ConfigureAwait(false);
                return new AdminAreaList(rows.Select(r => new AdminAreaItem("Municipality", r.Id, r.NameEn, r.Enabled > 0,
                    r.Enabled, r.Total, r.Providers, r.Open)).ToList());
            }

            default:
            {
                var districts = db.Set<District>().AsNoTracking();
                if (!string.IsNullOrEmpty(q))
                {
                    districts = districts.Where(d => d.NameEn.Contains(q) || d.NameNe.Contains(q));
                }

                var rows = await districts.OrderBy(d => d.NameEn).Select(d => new
                {
                    d.Id, d.NameEn,
                    Enabled = wards.Count(w => w.IsEnabled && db.Set<Municipality>().Any(m => m.Id == w.MunicipalityId && m.DistrictId == d.Id)),
                    Total = wards.Count(w => db.Set<Municipality>().Any(m => m.Id == w.MunicipalityId && m.DistrictId == d.Id)),
                }).ToListAsync(ct).ConfigureAwait(false);
                return new AdminAreaList(rows.Select(r => new AdminAreaItem("District", r.Id, r.NameEn, r.Enabled > 0,
                    r.Enabled, r.Total, 0, 0)).ToList());
            }
        }
    }

    public async Task<AreasDisabled> DisableAsync(AdminAreaChangeRequest input, CancellationToken ct)
    {
        var wardIds = await WardsAsync(input, ct).ConfigureAwait(false);
        var staffId = currentUser.RequireUserId();
        var reason = input.Reason!.Text!.Trim();
        var changed = await db.Set<Ward>().Where(w => wardIds.Contains(w.Id) && w.IsEnabled).ToListAsync(ct).ConfigureAwait(false);
        foreach (var ward in changed)
        {
            ward.IsEnabled = false;
        }

        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => wardIds.Contains(b.WardId) && Active.Contains(b.Status))
            .Select(b => new { b.CustomerUserId, b.BookingNumber }).ToListAsync(ct).ConfigureAwait(false);
        audit.Add("area.disable", nameof(Ward), string.Join(',', wardIds), staffId, currentUser.StaffRole(),
            after: new { wardIds, disabled = changed.Count, activeBookingsContinuing = bookings.Count }, note: reason);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        // Customers with bookings there are told that their booking carries on.
        foreach (var customer in bookings.GroupBy(b => b.CustomerUserId))
        {
            var numbers = string.Join(", ", customer.Select(b => b.BookingNumber));
            await AdminPeople.NotifyAsync(db, customer.Key, "area.disabled",
                "New bookings paused in your area",
                $"New bookings are paused in your area for now. Your booking {numbers} carries on as planned.",
                "तपाईंको क्षेत्रमा नयाँ बुकिङ रोकिएको छ",
                $"तपाईंको क्षेत्रमा अहिले नयाँ बुकिङ रोकिएको छ। तपाईंको बुकिङ {numbers} योजना अनुसार जारी रहन्छ।", ct)
                .ConfigureAwait(false);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var query = wardIds.Count == 1
            ? $"wardId={wardIds[0].ToString(CultureInfo.InvariantCulture)}&active=true"
            : $"municipalityId={input.MunicipalityId?.ToString(CultureInfo.InvariantCulture)}&active=true";
        return new AreasDisabled(changed.Count, bookings.Count, new AdminDrillDown("bookings", query));
    }

    public async Task<AreasEnabled> EnableAsync(AdminAreaChangeRequest input, CancellationToken ct)
    {
        var wardIds = await WardsAsync(input, ct).ConfigureAwait(false);
        var changed = await db.Set<Ward>().Where(w => wardIds.Contains(w.Id) && !w.IsEnabled).ToListAsync(ct).ConfigureAwait(false);
        foreach (var ward in changed)
        {
            ward.IsEnabled = true;
        }

        audit.Add("area.enable", nameof(Ward), string.Join(',', wardIds), currentUser.RequireUserId(), currentUser.StaffRole(),
            after: new { wardIds, enabled = changed.Count }, note: input.Reason!.Text!.Trim());
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new AreasEnabled(changed.Count);
    }

    private async Task<List<int>> WardsAsync(AdminAreaChangeRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.MunicipalityId is { } municipalityId)
        {
            var ids = await db.Set<Ward>().AsNoTracking().Where(w => w.MunicipalityId == municipalityId).Select(w => w.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            return ids.Count > 0 ? ids : throw AppException.NotFound();
        }

        var wanted = input.WardIds!.Distinct().ToList();
        var found = await db.Set<Ward>().AsNoTracking().Where(w => wanted.Contains(w.Id)).Select(w => w.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        return found.Count == wanted.Count ? found : throw AppException.NotFound();
    }

    // ---------- reason codes ----------

    public async Task<AdminReasonList> ReasonsAsync(string? listCode, bool includeInactive, CancellationToken ct)
    {
        var reasons = db.Set<ReasonCode>().AsNoTracking();
        if (listCode is not null)
        {
            reasons = reasons.Where(r => r.ListCode == listCode);
        }

        if (!includeInactive)
        {
            reasons = reasons.Where(r => r.IsActive);
        }

        var rows = await reasons.OrderBy(r => r.ListCode).ThenBy(r => r.SortOrder).ThenBy(r => r.Id).ToListAsync(ct)
            .ConfigureAwait(false);
        return new AdminReasonList(rows.Select(View).ToList());
    }

    /// <summary>The active reasons of one list, in order, for the dialogs of any staff member.</summary>
    public async Task<StaffReasonList> StaffReasonsAsync(string listCode, CancellationToken ct)
    {
        var rows = await db.Set<ReasonCode>().AsNoTracking()
            .Where(r => r.ListCode == listCode && r.IsActive)
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
            .Select(r => new StaffReasonOption(r.Code, r.LabelEn, r.RequiresText, r.IsCustomerCaused))
            .ToListAsync(ct).ConfigureAwait(false);
        return new StaffReasonList(listCode, rows);
    }

    public async Task<AdminReasonItem> CreateReasonAsync(AdminReasonCreateRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsCustomerCaused is not null && input.ListCode != ReasonLists.AdminCancel)
        {
            throw FieldErrors.Invalid("isCustomerCaused", "NOT_ALLOWED", "Only admin-cancel reasons say whether the customer caused it.");
        }

        if (await db.Set<ReasonCode>().AnyAsync(r => r.ListCode == input.ListCode && r.Code == input.Code, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, "DUPLICATE_CODE", "This list already has a reason with this code.");
        }

        var order = input.SortOrder ?? (await db.Set<ReasonCode>().Where(r => r.ListCode == input.ListCode)
            .MaxAsync(r => (int?)r.SortOrder, ct).ConfigureAwait(false) ?? 0) + 1;
        var reason = new ReasonCode
        {
            ListCode = input.ListCode!, Code = input.Code!, LabelEn = input.LabelEn!.Trim(), LabelNe = input.LabelNe!.Trim(),
            RequiresText = input.RequiresText ?? false, IsCustomerCaused = input.IsCustomerCaused, IsActive = true,
            SortOrder = order,
        };
        db.Set<ReasonCode>().Add(reason);
        audit.Add("reason-code.create", nameof(ReasonCode), $"{reason.ListCode}/{reason.Code}", currentUser.RequireUserId(),
            currentUser.StaffRole(), after: new { reason.LabelEn, reason.LabelNe, reason.RequiresText, reason.IsCustomerCaused, reason.SortOrder });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await db.Entry(reason).ReloadAsync(ct).ConfigureAwait(false); // the stored time (to the millisecond) makes the ETag
        return View(reason);
    }

    public async Task<AdminReasonItem> UpdateReasonAsync(string listCode, string code, string? ifMatch,
        AdminReasonUpdateRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var reason = await db.Set<ReasonCode>().FirstOrDefaultAsync(r => r.ListCode == listCode && r.Code == code, ct)
                         .ConfigureAwait(false)
                     ?? throw AppException.NotFound();
        Concurrency.Require(ifMatch, ETagOf(reason));
        if (input.IsCustomerCaused is not null && listCode != ReasonLists.AdminCancel)
        {
            throw FieldErrors.Invalid("isCustomerCaused", "NOT_ALLOWED", "Only admin-cancel reasons say whether the customer caused it.");
        }

        var before = new { reason.LabelEn, reason.LabelNe, reason.RequiresText, reason.IsCustomerCaused, reason.IsActive, reason.SortOrder };
        reason.LabelEn = input.LabelEn?.Trim() ?? reason.LabelEn;
        reason.LabelNe = input.LabelNe?.Trim() ?? reason.LabelNe;
        reason.RequiresText = input.RequiresText ?? reason.RequiresText;
        reason.IsCustomerCaused = listCode == ReasonLists.AdminCancel ? input.IsCustomerCaused ?? reason.IsCustomerCaused : null;
        reason.IsActive = input.IsActive ?? reason.IsActive;
        reason.SortOrder = input.SortOrder ?? reason.SortOrder;
        audit.Add("reason-code.update", nameof(ReasonCode), $"{listCode}/{code}", currentUser.RequireUserId(),
            currentUser.StaffRole(), before: before,
            after: new { reason.LabelEn, reason.LabelNe, reason.RequiresText, reason.IsCustomerCaused, reason.IsActive, reason.SortOrder });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await db.Entry(reason).ReloadAsync(ct).ConfigureAwait(false); // the stored time (to the millisecond) makes the ETag
        return View(reason);
    }

    /// <summary>Changes whenever anything shown changes (not only the time, which two quick edits can share).</summary>
    internal static string ETagOf(ReasonCode reason) =>
        Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('|',
            reason.Id, reason.LabelEn, reason.LabelNe, reason.RequiresText, reason.IsCustomerCaused, reason.IsActive,
            reason.SortOrder, (reason.UpdatedAt ?? reason.CreatedAt).Ticks))).AsSpan(0, 12));

    private static AdminReasonItem View(ReasonCode r) =>
        new(r.ListCode, r.Code, r.LabelEn, r.LabelNe, r.RequiresText, r.IsCustomerCaused, r.IsActive, r.SortOrder, ETagOf(r));
}
