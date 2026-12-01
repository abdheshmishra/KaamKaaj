using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ApplicationCheckConfiguration : IEntityTypeConfiguration<ApplicationCheck>
{
    public void Configure(EntityTypeBuilder<ApplicationCheck> builder)
    {
        var appendOnlyTrigger = AppendOnlyTables.Get(ProviderTables.Schema, "ApplicationChecks").TriggerName;
        builder.ToTable("ApplicationChecks", ProviderTables.Schema, t => t.HasTrigger(appendOnlyTrigger));
        builder.HasKey(x => x.Id);
        builder.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.ApplicationId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CheckedByUserId);
        builder.Property(x => x.CheckCode).IsCode(50);
        builder.Property(x => x.Note).HasMaxLength(500);
    }
}
