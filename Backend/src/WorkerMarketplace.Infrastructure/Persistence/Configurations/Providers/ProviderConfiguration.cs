using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        builder.ToTable("Providers", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<ProviderType>(nameof(Provider.Type));
            t.HasEnumCheck<ProviderStatus>(nameof(Provider.Status));
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Providers_PublicId");
        builder.Property(x => x.Type).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId);
        builder.Property(x => x.DisplayName).HasMaxLength(150);
        builder.Property(x => x.RatingAverage).HasPrecision(3, 2);
        builder.Property(x => x.RatingCount).HasDefaultValue(0);
        builder.Property(x => x.CompletedJobCount).HasDefaultValue(0);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.ProfilePhotoFileId);
        builder.Property(x => x.BioEn).HasMaxLength(500);
        builder.Property(x => x.BioNe).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();

        // One individual provider per person.
        builder.HasIndex(x => x.OwnerUserId, "UX_Providers_OwnerUserId_Individual")
            .IsUnique()
            .HasFilter("[Type] = 'Individual'");

        builder.HasIndex(x => new { x.Status, x.Type }, "IX_Providers_Status_Type")
            .IncludeProperties(x => new { x.RatingAverage, x.RatingCount, x.CompletedJobCount });
    }
}
