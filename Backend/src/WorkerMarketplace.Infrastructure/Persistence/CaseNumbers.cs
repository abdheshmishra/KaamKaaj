using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>SQL Server version of the case number sequence.</summary>
internal sealed class CaseNumbers(AppDbContext db) : ICaseNumbers
{
    public async Task<string> NextCaseNumberAsync(CancellationToken ct)
    {
        var sql = $"SELECT NEXT VALUE FOR [{TrustTables.Schema}].[{TrustTables.CaseNumberSequence}] AS [Value]";
#pragma warning disable EF1002 // The SQL holds only our own constant names, no user input.
        var numbers = await db.Database.SqlQueryRaw<long>(sql).ToListAsync(ct).ConfigureAwait(false);
#pragma warning restore EF1002
        return "CS-" + numbers[0].ToString(CultureInfo.InvariantCulture);
    }
}
