using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Commission per category, for pricing staff. A change never edits the current rule: the current rule ends now and
/// a new one starts now, so the history is kept. Changes apply to new bookings only.
/// </summary>
public sealed class CommissionAdminService(IAppDbContext db, IClock clock, ICurrentUser currentUser, AuditTrail audit)
{
    /// <summary>The ETag of a commission rule (rules are never edited, so the ID identifies the version).</summary>
    public static string RuleETag(int ruleId) => "rule-" + ruleId.ToString(CultureInfo.InvariantCulture);

    public async Task<CommissionList> CommissionAsync(CancellationToken ct)
    {
        var currentRules = db.Set<CommissionRule>().AsNoTracking().Where(rule => rule.EffectiveTo == null);
        var rows = await (from category in db.Set<ServiceCategory>().AsNoTracking()
                          join rule in currentRules on category.Id equals rule.CategoryId into rules
                          from rule in rules.DefaultIfEmpty()
                          join user in db.Set<User>().AsNoTracking() on rule.CreatedByUserId equals user.Id into users
                          from user in users.DefaultIfEmpty()
                          orderby category.SortOrder
                          select new { category, rule, Name = user == null ? null : user.FullName })
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var items = rows
            .Select(x => new CommissionItem(x.category.PublicId, x.category.NameEn, x.rule?.CommissionPercent,
                x.rule?.EffectiveFrom, x.Name, x.rule is null ? null : RuleETag(x.rule.Id)))
            .ToList();
        return new CommissionList(items);
    }

    /// <summary>
    /// Sets a new commission for a category, in one transaction. If-Match must be the current rule's ETag; a category
    /// without a rule needs If-None-Match: *.
    /// </summary>
    public async Task<CommissionChangeResult> ChangeCommissionAsync(CommissionChangeRequest request, string? ifMatch,
        string? ifNoneMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await db.Set<ServiceCategory>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.PublicId == request.CategoryId, ct)
            .ConfigureAwait(false) ?? throw CatalogErrors.UnknownCategory();
        var newPercent = request.CommissionPercent!.Value;
        var now = clock.UtcNow.UtcDateTime;

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var current = await db.Set<CommissionRule>().AsNoTracking()
                .FirstOrDefaultAsync(rule => rule.CategoryId == category.Id && rule.EffectiveTo == null, token)
                .ConfigureAwait(false);
            if (current is null)
            {
                RequireFirstRuleHeader(ifMatch, ifNoneMatch);
            }
            else
            {
                await EndCurrentRuleAsync(current, ifMatch, now, token).ConfigureAwait(false);
            }

            db.Set<CommissionRule>().Add(new CommissionRule
            {
                CategoryId = category.Id,
                CommissionPercent = newPercent,
                EffectiveFrom = now,
            });
            audit.Add("commission.change", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { request.CommissionPercent },
                note: request.Reason?.Text, before: new { CommissionPercent = current?.CommissionPercent });
            await SaveNewRuleAsync(token).ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
            return new CommissionChangeResult(category.PublicId, newPercent, now, current?.CommissionPercent);
        }, ct).ConfigureAwait(false);
    }

    public async Task<CommissionHistory> CommissionHistoryAsync(Guid categoryId, CancellationToken ct)
    {
        var category = await db.Set<ServiceCategory>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.PublicId == categoryId, ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();
        var rows = await (from rule in db.Set<CommissionRule>().AsNoTracking()
                          join user in db.Set<User>().AsNoTracking() on rule.CreatedByUserId equals user.Id into users
                          from user in users.DefaultIfEmpty()
                          where rule.CategoryId == category.Id
                          orderby rule.EffectiveFrom descending, rule.Id descending
                          select new CommissionVersion(rule.CommissionPercent, rule.EffectiveFrom, rule.EffectiveTo,
                              user == null ? null : user.FullName))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return new CommissionHistory(rows);
    }

    /// <summary>The first rule for a category must be sent with If-None-Match: * (and no If-Match).</summary>
    private static void RequireFirstRuleHeader(string? ifMatch, string? ifNoneMatch)
    {
        if (Concurrency.Normalise(ifNoneMatch ?? "") == "*")
        {
            return;
        }

        throw string.IsNullOrWhiteSpace(ifMatch)
            ? new AppException(ErrorKind.PreconditionRequired, ErrorCodes.PreconditionRequired,
                "The first rule for a category needs If-None-Match: *.")
            : Concurrency.Changed();
    }

    /// <summary>
    /// Ends the current rule now. Only the end time may change on an existing rule; if a parallel change ended it
    /// first, this finds nothing and the answer is 412.
    /// </summary>
    private async Task EndCurrentRuleAsync(CommissionRule current, string? ifMatch, DateTime now, CancellationToken ct)
    {
        Concurrency.Require(ifMatch, RuleETag(current.Id));
        var ended = await db.Set<CommissionRule>()
            .Where(rule => rule.Id == current.Id && rule.EffectiveTo == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(rule => rule.EffectiveTo, now), ct)
            .ConfigureAwait(false);
        if (ended == 0)
        {
            throw Concurrency.Changed();
        }
    }

    private async Task SaveNewRuleAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another "first rule" won the race (a category has one current rule at most).
            throw Concurrency.Changed();
        }
    }
}
