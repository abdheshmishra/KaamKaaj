using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords", OperationsTables.Schema, t =>
            t.HasCheck(
                nameof(IdempotencyRecord.ResponseBodyJson),
                "[ResponseBodyJson] IS NULL OR ISJSON([ResponseBodyJson]) = 1"));
        builder.HasKey(x => new { x.UserId, x.IdempotencyKey });
        builder.Property(x => x.IdempotencyKey).IsCode(64);
        builder.Property(x => x.Endpoint).IsCode(200);
        builder.Property(x => x.RequestHash).HasColumnType("varbinary(32)");

        // Used to clean up expired keys.
        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("IX_IdempotencyRecords_ExpiresAt");
    }
}
