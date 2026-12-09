using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>SQL Server versions of the booking calendar lock (<c>sp_getapplock</c>) and number sequence.</summary>
internal sealed class BookingCalendar(AppDbContext db) : IBookingCalendar
{
    private const int LockWaitMilliseconds = 10_000;

    public async Task LockProviderAsync(long providerId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A provider lock needs an open transaction.");
        }

        var resource = "provider-" + providerId.ToString(CultureInfo.InvariantCulture);
        var results = await db.Database.SqlQuery<int>($"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = {LockWaitMilliseconds};
                SELECT @result AS [Value];
                """)
            .ToListAsync(ct).ConfigureAwait(false);

        // 0 = granted at once, 1 = granted after waiting; below 0 means we did not get it.
        if (results.Count == 0 || results[0] < 0)
        {
            throw new TimeoutException("Could not lock the provider's calendar in time.");
        }
    }

    public async Task<string> NextBookingNumberAsync(CancellationToken ct)
    {
        var sql = $"SELECT NEXT VALUE FOR [{BookingTables.Schema}].[{BookingTables.NumberSequence}] AS [Value]";
#pragma warning disable EF1002 // The SQL holds only our own constant names, no user input.
        var numbers = await db.Database.SqlQueryRaw<long>(sql).ToListAsync(ct).ConfigureAwait(false);
#pragma warning restore EF1002
        return "WM-" + numbers[0].ToString(CultureInfo.InvariantCulture);
    }
}
