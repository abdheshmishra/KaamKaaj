using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>SQL Server version of the ledger account lookup; ids are remembered for the rest of the request.</summary>
internal sealed class LedgerAccounts(AppDbContext db) : ILedgerAccounts
{
    private const string FindOrAddSql = """
        SET NOCOUNT ON;
        DECLARE @id int = (SELECT [Id] FROM [pay].[LedgerAccounts] WITH (UPDLOCK, HOLDLOCK)
            WHERE [AccountType] = @type AND (([ProviderId] IS NULL AND @provider IS NULL) OR [ProviderId] = @provider));
        IF @id IS NULL
        BEGIN
            INSERT INTO [pay].[LedgerAccounts] ([AccountType], [ProviderId]) VALUES (@type, @provider);
            SET @id = CAST(SCOPE_IDENTITY() AS int);
        END
        SELECT @id AS [Value];
        """;

    private readonly Dictionary<(LedgerAccountType, long?), int> _known = [];

    public async Task<int> IdOfAsync(LedgerAccountType type, long? providerId, CancellationToken ct)
    {
        if (LedgerAccount.IsProviderAccount(type) != providerId.HasValue)
        {
            throw new ArgumentException($"{type} accounts {(providerId.HasValue ? "have no" : "need a")} provider.",
                nameof(providerId));
        }

        if (_known.TryGetValue((type, providerId), out var known))
        {
            return known;
        }

        int id;
        try
        {
            id = await FindOrAddAsync(type, providerId, ct).ConfigureAwait(false);
        }
        catch (SqlException error) when (error.Number is 2601 or 2627)
        {
            // Two requests made the same new provider account at once: the other one won, so read its id.
            id = await FindOrAddAsync(type, providerId, ct).ConfigureAwait(false);
        }

        _known[(type, providerId)] = id;
        return id;
    }

    private async Task<int> FindOrAddAsync(LedgerAccountType type, long? providerId, CancellationToken ct)
    {
        var ids = await db.Database.SqlQueryRaw<int>(FindOrAddSql,
                new SqlParameter("@type", type.ToString()),
                new SqlParameter("@provider", System.Data.SqlDbType.BigInt) { Value = (object?)providerId ?? DBNull.Value })
            .ToListAsync(ct).ConfigureAwait(false);
        return ids[0];
    }
}
