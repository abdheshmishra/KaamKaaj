using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Customers.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Application.Customers;

/// <summary>
/// The customer's saved addresses (/me/addresses). Only the customer's own addresses are ever found; anything else
/// is "not found". Deleting hides the address; bookings keep their own copy of the address text.
/// </summary>
public sealed class AddressService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<AddressList> ListAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var addresses = await db.Set<Address>().AsNoTracking()
            .Where(a => a.UserId == userId && !a.IsDeleted)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var wards = await WardsAsync(addresses.Select(a => a.WardId), ct).ConfigureAwait(false);
        return new AddressList(addresses.Select(a => ViewOf(a, wards[a.WardId])).ToList());
    }

    public async Task<AddressView> GetAsync(Guid addressId, CancellationToken ct)
    {
        var address = await FindMineAsync(addressId, ct).ConfigureAwait(false);
        return await ViewOfAsync(address, ct).ConfigureAwait(false);
    }

    public async Task<AddressView> AddAsync(AddressInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        await EnsureWardUsableAsync(input.WardId!.Value, ct).ConfigureAwait(false);
        var address = new Address { UserId = currentUser.RequireUserId() };
        Fill(address, input);
        db.Set<Address>().Add(address);
        await SaveWithOneDefaultAsync(address, ct).ConfigureAwait(false);
        return await ViewOfAsync(address, ct).ConfigureAwait(false);
    }

    public async Task<AddressView> UpdateAsync(Guid addressId, AddressInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var address = await FindMineAsync(addressId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(address.RowVersion));
        await EnsureWardUsableAsync(input.WardId!.Value, ct).ConfigureAwait(false);
        Fill(address, input);
        await SaveWithOneDefaultAsync(address, ct).ConfigureAwait(false);
        return await ViewOfAsync(address, ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid addressId, CancellationToken ct)
    {
        var address = await FindMineAsync(addressId, ct).ConfigureAwait(false);
        address.IsDeleted = true;
        address.IsDefault = false;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task<Address> FindMineAsync(Guid addressId, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return await db.Set<Address>()
                   .FirstOrDefaultAsync(a => a.PublicId == addressId && a.UserId == userId && !a.IsDeleted, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>New and edited addresses must be in an area we serve now.</summary>
    private async Task EnsureWardUsableAsync(int wardId, CancellationToken ct)
    {
        var ward = await db.Set<Ward>().AsNoTracking()
            .Where(w => w.Id == wardId)
            .Select(w => new { w.IsEnabled })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (ward is null)
        {
            throw FieldErrors.Invalid("wardId", "AREA_UNKNOWN");
        }

        if (!ward.IsEnabled)
        {
            throw FieldErrors.Invalid("wardId", "AREA_NOT_ENABLED", "We don't serve this area yet.");
        }
    }

    private static void Fill(Address address, AddressInput input)
    {
        address.Label = input.Label!.Trim();
        address.WardId = input.WardId!.Value;
        address.StreetLandmark = input.StreetLandmark!.Trim();
        address.Latitude = input.Latitude;
        address.Longitude = input.Longitude;
        address.IsDefault = input.IsDefault == true;
    }

    /// <summary>
    /// Saves the address. When it is the new default, the old default is switched off first, in the same transaction,
    /// so the database's one-default rule never sees two defaults at once.
    /// </summary>
    private async Task SaveWithOneDefaultAsync(Address address, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            if (address.IsDefault)
            {
                await db.Set<Address>()
                    .Where(a => a.UserId == address.UserId && a.IsDefault && !a.IsDeleted && a.Id != address.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(a => a.IsDefault, false), attemptToken)
                    .ConfigureAwait(false);
            }

            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    private async Task<AddressView> ViewOfAsync(Address address, CancellationToken ct)
    {
        var wards = await WardsAsync([address.WardId], ct).ConfigureAwait(false);
        return ViewOf(address, wards[address.WardId]);
    }

    private static AddressView ViewOf(Address address, AddressWard ward) =>
        new(address.PublicId, address.Label, ward, address.StreetLandmark, address.Latitude, address.Longitude,
            HasPin: address.Latitude is not null, address.IsDefault, Concurrency.ETag(address.RowVersion));

    private async Task<Dictionary<int, AddressWard>> WardsAsync(IEnumerable<int> wardIds, CancellationToken ct)
    {
        var ids = wardIds.Distinct().ToList();
        var wards = await (
                from ward in db.Set<Ward>().AsNoTracking()
                join municipality in db.Set<Municipality>().AsNoTracking() on ward.MunicipalityId equals municipality.Id
                join district in db.Set<District>().AsNoTracking() on municipality.DistrictId equals district.Id
                where ids.Contains(ward.Id)
                select new AddressWard(ward.Id, ward.WardNo,
                    new MunicipalityRef(municipality.Id, municipality.NameEn),
                    new DistrictRef(district.Id, district.NameEn), ward.IsEnabled))
            .ToListAsync(ct).ConfigureAwait(false);
        return wards.ToDictionary(w => w.WardId);
    }
}
