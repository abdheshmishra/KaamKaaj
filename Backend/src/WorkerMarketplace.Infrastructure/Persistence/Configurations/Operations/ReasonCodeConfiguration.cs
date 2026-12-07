using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

internal sealed class ReasonCodeConfiguration : IEntityTypeConfiguration<ReasonCode>
{
    public void Configure(EntityTypeBuilder<ReasonCode> builder)
    {
        builder.ToTable("ReasonCodes", OperationsTables.Schema, t =>
            t.HasCheck(nameof(ReasonCode.ListCode), ModelHelpers.InList(nameof(ReasonCode.ListCode), ReasonLists.All)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ListCode).IsCode(50);
        builder.Property(x => x.Code).IsCode(50);
        builder.Property(x => x.LabelEn).HasMaxLength(150);
        builder.Property(x => x.LabelNe).HasMaxLength(150);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.HasIndex(x => new { x.ListCode, x.Code }).IsUnique().HasDatabaseName("UX_ReasonCodes_ListCode_Code");

        builder.HasData(ReasonCodeSeed.Rows.Select((row, index) => new ReasonCode
        {
            Id = index + 1,
            ListCode = row.ListCode,
            Code = row.Code,
            LabelEn = row.LabelEn,
            RequiresText = row.Code == "other",
            SortOrder = row.SortOrder,
            IsActive = true,
            CreatedAt = ModelHelpers.SeedTimeUtc,
        }));
    }
}
