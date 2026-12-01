using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles", IdentityTables.Schema);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion<short>().ValueGeneratedNever();
        builder.Property(x => x.Code).IsCode(30);
        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Roles_Code");
        builder.Property(x => x.Name).HasMaxLength(60);

        builder.HasData(
            new Role { Id = RoleId.Customer, Code = "Customer", Name = "Customer" },
            new Role { Id = RoleId.IndividualWorker, Code = "IndividualWorker", Name = "Individual worker" },
            new Role { Id = RoleId.CompanyAdmin, Code = "CompanyAdmin", Name = "Company admin" },
            new Role { Id = RoleId.CompanyMember, Code = "CompanyMember", Name = "Company team member" },
            new Role { Id = RoleId.Admin, Code = "Admin", Name = "Admin" },
            new Role { Id = RoleId.SupportAgent, Code = "SupportAgent", Name = "Support agent" });
    }
}
