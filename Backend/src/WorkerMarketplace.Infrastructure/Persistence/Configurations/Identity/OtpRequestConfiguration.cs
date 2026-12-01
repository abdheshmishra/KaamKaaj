using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class OtpRequestConfiguration : IEntityTypeConfiguration<OtpRequest>
{
    public void Configure(EntityTypeBuilder<OtpRequest> builder)
    {
        IdentityTables.AppendOnly(builder, "OtpRequests", t => t.HasEnumCheck<OtpPurpose>(nameof(OtpRequest.Purpose)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PhoneNumber).IsCode(15);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.Property(x => x.Purpose).IsEnumText();
        builder.Property(x => x.CodeHash).HasColumnType("varbinary(32)");
        builder.Property(x => x.AttemptCount).HasDefaultValue((byte)0);
        builder.Property(x => x.MaxAttempts).HasDefaultValue((byte)5);
        builder.Property(x => x.RequestIp).IsCode(45);
        builder.Property(x => x.DeviceId).IsCode(64);
        // Rate limits and "latest active code" lookup.
        builder.HasIndex(x => new { x.PhoneNumber, x.Purpose, x.CreatedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_OtpRequests_PhoneNumber_Purpose_CreatedAt");
    }
}
