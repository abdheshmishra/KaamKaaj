using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ProviderServiceConfiguration : IEntityTypeConfiguration<ProviderService>
{
    public void Configure(EntityTypeBuilder<ProviderService> builder)
    {
        builder.ToTable("ProviderServices", ProviderTables.Schema, t =>
        {
            t.IsTemporal(h =>
            {
                h.HasPeriodStart("ValidFromUtc");
                h.HasPeriodEnd("ValidToUtc");
                h.UseHistoryTable("ProviderServicesHistory", ProviderTables.Schema);
            });
            t.HasEnumCheck<RateStatus>(nameof(ProviderService.RateStatus));
        });

        // SQL Server requires plain datetime2 for the period columns (the datetime2(3) convention doesn't apply).
        builder.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.HasKey(x => new { x.ProviderId, x.ServiceId });
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId);
        builder.Property(x => x.Rate).HasPrecision(18, 2);
        builder.Property(x => x.RateStatus).IsEnumText();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
