using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Files;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("Files", "fil", t =>
        {
            t.HasEnumCheck<FilePurpose>(nameof(StoredFile.Purpose));
            t.HasEnumCheck<FileSensitivity>(nameof(StoredFile.Sensitivity));
            t.HasEnumCheck<FileScanStatus>(nameof(StoredFile.ScanStatus));
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Files_PublicId");
        builder.Property(x => x.StorageKey).HasMaxLength(400);
        builder.HasIndex(x => x.StorageKey).IsUnique().HasDatabaseName("UX_Files_StorageKey");
        builder.Property(x => x.OriginalFileName).HasMaxLength(255);
        builder.Property(x => x.ContentType).IsCode(100);
        builder.Property(x => x.Sha256).HasColumnType("varbinary(32)");
        builder.Property(x => x.Purpose).IsEnumText();
        builder.Property(x => x.Sensitivity).IsEnumText();
        builder.Property(x => x.ScanStatus).IsEnumText();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId);
    }
}
