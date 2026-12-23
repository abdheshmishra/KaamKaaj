using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        // Every past value is kept in ops.SystemSettingsHistory (FR-ADM-012).
        builder.ToTable("SystemSettings", OperationsTables.Schema, t =>
        {
            t.IsTemporal(h =>
            {
                h.HasPeriodStart("ValidFromUtc");
                h.HasPeriodEnd("ValidToUtc");
                h.UseHistoryTable("SystemSettingsHistory", OperationsTables.Schema);
            });
            t.HasCheck(nameof(SystemSetting.ValueType),
                ModelHelpers.InList(nameof(SystemSetting.ValueType), SettingValueTypes.All));
        });
        builder.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.HasKey(x => x.Key);
        builder.Property(x => x.Key).IsCode(100);
        builder.Property(x => x.Value).HasMaxLength(400);
        builder.Property(x => x.ValueType).IsCode(20);
        builder.Property(x => x.Description).HasMaxLength(300);
    }
}
