using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

internal sealed class ProductEventConfiguration : IEntityTypeConfiguration<ProductEvent>
{
    public void Configure(EntityTypeBuilder<ProductEvent> builder)
    {
        builder.ToTable("ProductEvents", OperationsTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(OperationsTables.Schema, "ProductEvents").TriggerName);
            t.HasCheck(nameof(ProductEvent.EventType),
                ModelHelpers.InList(nameof(ProductEvent.EventType), ProductEventTypes.All));
            t.HasCheck(nameof(ProductEvent.PropsJson), "[PropsJson] IS NULL OR ISJSON([PropsJson]) = 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).IsCode(50);
        builder.Property(x => x.PropsJson).HasMaxLength(2000);
        builder.HasIndex(x => new { x.EventType, x.OccurredAt }).HasDatabaseName("IX_ProductEvents_EventType_OccurredAt");
    }
}
