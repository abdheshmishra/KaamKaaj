using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ProviderServiceAreaConfiguration : IEntityTypeConfiguration<ProviderServiceArea>
{
    public void Configure(EntityTypeBuilder<ProviderServiceArea> builder)
    {
        builder.ToTable("ProviderServiceAreas", ProviderTables.Schema);
        builder.HasKey(x => new { x.ProviderId, x.WardId });
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // Finds the providers who serve an area.
        builder.HasIndex(x => x.WardId, "IX_ProviderServiceAreas_WardId")
            .IncludeProperties(x => new { x.ProviderId, x.IsActive });
    }
}
