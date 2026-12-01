using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Price ranges, fees (pricing staff) and commission per category (API_PAYMENTS_ADMIN_SUPPORT §6, D-011, D-014,
/// FR-CAT-004…009). Changes apply to new bookings only; bookings keep their own copy.
/// A narrower range marks providers' rates outside it OutOfRange (not bookable for that service until they update it).
/// </summary>
public sealed class PricingAdmin(IAppDbContext db, IClock clock, ICurrentUser currentUser, AuditTrail audit)
{
    public const string PreviewOutdated = "PREVIEW_OUTDATED";
    private const string FeeNote = "Visit and inspection fee amounts depend on open decision OD-04b.";

    public async Task<PricingRuleList> RulesAsync(Guid? categoryId, CancellationToken ct)
    {
        var query = from s in db.Set<Service>().AsNoTracking()
                    join c in db.Set<ServiceCategory>().AsNoTracking() on s.CategoryId equals c.Id
                    join u in db.Set<User>().AsNoTracking() on s.UpdatedByUserId equals u.Id into changedBy
                    from u in changedBy.DefaultIfEmpty()
                    select new { s, c, ChangedByName = u == null ? null : u.FullName };
        if (categoryId is { } cid)
        {
            query = query.Where(x => x.c.PublicId == cid);
        }

        var rows = await query.OrderBy(x => x.c.SortOrder).ThenBy(x => x.s.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var counts = await db.Set<ProviderService>().AsNoTracking().Where(r => r.IsActive && r.Rate != null)
            .GroupBy(r => r.ServiceId)
            .Select(g => new { g.Key, WithRates = g.Count(), OutOfRange = g.Count(r => r.RateStatus == RateStatus.OutOfRange) })
            .ToDictionaryAsync(x => x.Key, ct).ConfigureAwait(false);
        return new PricingRuleList(rows.Select(x => new PricingRule(x.s.PublicId, x.s.NameEn, x.c.NameEn, x.s.BookingMode,
            x.s.PriceBasis, x.s.MinPrice, x.s.MaxPrice, x.s.VisitFee, x.s.InspectionFee, x.s.FeeDisclosureEn, x.s.FeeDisclosureNe,
            counts.TryGetValue(x.s.Id, out var n) ? n.WithRates : 0, counts.TryGetValue(x.s.Id, out var o) ? o.OutOfRange : 0,
            x.s.UpdatedAtUtc is { } at ? new ChangedBy(x.ChangedByName, at) : null,
            Concurrency.ETag(x.s.RowVersion))).ToList(), FeeNote);
    }

    /// <summary>Which providers' rates would fall outside the new range (none until provider rates exist).</summary>
    public async Task<PricePreview> PreviewAsync(Guid serviceId, PricePreviewRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var service = await FindServiceAsync(serviceId, ct).ConfigureAwait(false);
        var affected = await AffectedAsync(service.Id, request.MinPrice, request.MaxPrice, ct).ConfigureAwait(false);
        return new PricePreview(affected.Count, affected, ExistingBookingsKeepPrice: true);
    }

    /// <summary>Providers whose active rate for the service would fall outside the range (display names only).</summary>
    private Task<List<AffectedProvider>> AffectedAsync(int serviceId, decimal? min, decimal? max, CancellationToken ct) =>
        (from r in db.Set<ProviderService>().AsNoTracking()
         join p in db.Set<Provider>().AsNoTracking() on r.ProviderId equals p.Id
         where r.ServiceId == serviceId && r.IsActive && r.Rate != null && r.RateStatus == RateStatus.Active
               && min != null && (r.Rate < min || r.Rate > max)
         orderby p.DisplayName
         select new AffectedProvider(p.PublicId, p.DisplayName, r.Rate!.Value)).ToListAsync(ct);

    public async Task<PricingUpdateResult> UpdateAsync(Guid serviceId, PricingUpdateRequest request, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var service = await FindServiceAsync(serviceId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));

        if (service.BookingMode != BookingMode.Quotation && request.MinPrice is null)
        {
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Fixed-price services need a price range.",
                new Dictionary<string, string[]> { ["minPrice"] = ["REQUIRED"], ["maxPrice"] = ["REQUIRED"] });
        }

        // Someone changed provider rates since the preview → the admin must look again (UX-14).
        var affected = await AffectedAsync(service.Id, request.MinPrice, request.MaxPrice, ct).ConfigureAwait(false);
        var affectedNow = affected.Count;
        if (request.ExpectedAffectedProviderCount != affectedNow)
        {
            throw new AppException(ErrorKind.Conflict, PreviewOutdated, "The number of affected providers changed. Preview again.")
                .WithDetail("affectedProviderCount", affectedNow);
        }

        var before = new { service.MinPrice, service.MaxPrice, service.VisitFee, service.InspectionFee };
        service.MinPrice = request.MinPrice;
        service.MaxPrice = request.MaxPrice;
        service.VisitFee = request.VisitFee;
        service.InspectionFee = request.InspectionFee;
        service.FeeDisclosureEn = string.IsNullOrWhiteSpace(request.FeeDisclosureEn) ? null : request.FeeDisclosureEn.Trim();
        service.FeeDisclosureNe = string.IsNullOrWhiteSpace(request.FeeDisclosureNe) ? null : request.FeeDisclosureNe.Trim();
        audit.Add("pricing.update", "Service", service.PublicId.ToString(), currentUser.UserId, currentUser.Role ?? "Staff",
            after: new { service.MinPrice, service.MaxPrice, service.VisitFee, service.InspectionFee }, note: request.Reason?.Text,
            before: before);
        // Rates outside the new range stop being bookable for this service until the provider updates them (FR-CAT-009).
        var outside = affected.Select(x => x.ProviderPublicId).ToList();
        var rows = await (from r in db.Set<ProviderService>()
                          join p in db.Set<Provider>() on r.ProviderId equals p.Id
                          where r.ServiceId == service.Id && outside.Contains(p.PublicId)
                          select r).ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            row.RateStatus = RateStatus.OutOfRange;
        }

        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed();
        }

        return new PricingUpdateResult(service.PublicId, service.MinPrice, service.MaxPrice, RatesMadeInactive: rows.Count,
            Concurrency.ETag(service.RowVersion));
    }

    // ---------- commission ----------

    public async Task<CommissionList> CommissionAsync(CancellationToken ct)
    {
        var rows = await (from c in db.Set<ServiceCategory>().AsNoTracking()
                          join r in db.Set<CommissionRule>().AsNoTracking().Where(r => r.EffectiveToUtc == null)
                              on c.Id equals r.CategoryId into rules
                          from r in rules.DefaultIfEmpty()
                          join u in db.Set<User>().AsNoTracking() on r.CreatedByUserId equals u.Id into users
                          from u in users.DefaultIfEmpty()
                          orderby c.SortOrder
                          select new { c, r, Name = u == null ? null : u.FullName }).ToListAsync(ct).ConfigureAwait(false);
        return new CommissionList(rows.Select(x => new CommissionItem(x.c.PublicId, x.c.NameEn, x.r?.CommissionPercent,
            x.r?.EffectiveFromUtc, x.Name, x.r is null ? null : RuleETag(x.r.Id))).ToList());
    }

    /// <summary>
    /// New commission for a category: the current rule ends now and a new row starts now, in one transaction.
    /// If-Match = the current rule's ETag; for a category without a rule, If-None-Match: * (API_PAYMENTS_ADMIN_SUPPORT §6).
    /// </summary>
    public async Task<CommissionChangeResult> ChangeCommissionAsync(CommissionChangeRequest request, string? ifMatch,
        string? ifNoneMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await db.Set<ServiceCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == request.CategoryId, ct)
            .ConfigureAwait(false) ?? throw CatalogAdmin.Validation("categoryId", "Unknown category.");
        var now = clock.UtcNow.UtcDateTime;

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using IDbContextTransaction? transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(token).ConfigureAwait(false)
                : null;
            var rules = db.Set<CommissionRule>();
            var current = await rules.AsNoTracking().FirstOrDefaultAsync(r => r.CategoryId == category.Id && r.EffectiveToUtc == null, token)
                .ConfigureAwait(false);
            if (current is null)
            {
                if (Concurrency.Normalise(ifNoneMatch ?? "") != "*")
                {
                    throw string.IsNullOrWhiteSpace(ifMatch)
                        ? new AppException(ErrorKind.PreconditionRequired, ErrorCodes.PreconditionRequired,
                            "The first rule for a category needs If-None-Match: *.")
                        : Concurrency.Changed();
                }
            }
            else
            {
                Concurrency.Require(ifMatch, RuleETag(current.Id));
                // Only the end time may change on an existing rule; a parallel change makes this update find nothing.
                var ended = await rules.Where(r => r.Id == current.Id && r.EffectiveToUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.EffectiveToUtc, now), token).ConfigureAwait(false);
                if (ended == 0)
                {
                    throw Concurrency.Changed();
                }
            }

            rules.Add(new CommissionRule
            {
                CategoryId = category.Id, CommissionPercent = request.CommissionPercent!.Value, EffectiveFromUtc = now,
            });
            audit.Add("commission.change", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { request.CommissionPercent },
                note: request.Reason?.Text, before: new { CommissionPercent = current?.CommissionPercent });
            try
            {
                await db.SaveChangesAsync(token).ConfigureAwait(false);
            }
            catch (DbUpdateException)
            {
                throw Concurrency.Changed(); // another "first rule" won the race (one current rule per category)
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            return new CommissionChangeResult(category.PublicId, request.CommissionPercent!.Value, now, current?.CommissionPercent);
        }, ct).ConfigureAwait(false);
    }

    public async Task<CommissionHistory> CommissionHistoryAsync(Guid categoryId, CancellationToken ct)
    {
        var category = await db.Set<ServiceCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == categoryId, ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();
        var rows = await (from r in db.Set<CommissionRule>().AsNoTracking()
                          join u in db.Set<User>().AsNoTracking() on r.CreatedByUserId equals u.Id into users
                          from u in users.DefaultIfEmpty()
                          where r.CategoryId == category.Id
                          orderby r.EffectiveFromUtc descending, r.Id descending
                          select new CommissionVersion(r.CommissionPercent, r.EffectiveFromUtc, r.EffectiveToUtc,
                              u == null ? null : u.FullName)).ToListAsync(ct).ConfigureAwait(false);
        return new CommissionHistory(rows);
    }

    public static string RuleETag(int ruleId) => "rule-" + ruleId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private async Task<Service> FindServiceAsync(Guid id, CancellationToken ct) =>
        await db.Set<Service>().FirstOrDefaultAsync(s => s.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();
}
