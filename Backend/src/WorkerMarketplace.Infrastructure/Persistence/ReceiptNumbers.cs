using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Persistence.Configurations.Payments;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>SQL Server version of the receipt number sequence.</summary>
internal sealed class ReceiptNumbers(AppDbContext db) : IReceiptNumbers
{
    public async Task<string> NextReceiptNumberAsync(CancellationToken ct)
    {
        var sql = $"SELECT NEXT VALUE FOR [{PaymentTables.Schema}].[{PaymentTables.ReceiptNumberSequence}] AS [Value]";
#pragma warning disable EF1002 // The SQL holds only our own constant names, no user input.
        var numbers = await db.Database.SqlQueryRaw<long>(sql).ToListAsync(ct).ConfigureAwait(false);
#pragma warning restore EF1002
        return "RC-" + numbers[0].ToString(CultureInfo.InvariantCulture);
    }
}
