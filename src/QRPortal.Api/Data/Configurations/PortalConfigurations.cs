using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

// Schema "app": QRPortal-managed data. Tenant isolation is enforced structurally: child rows reference
// their parent through (Id, PrimaryCustomerId) composite keys, so a row can never point at another tenant's data.

public class PrimaryCustomerConfig : IEntityTypeConfiguration<PrimaryCustomer>
{
    public void Configure(EntityTypeBuilder<PrimaryCustomer> b)
    {
        b.ToTable("PrimaryCustomer", "app");
        b.Audited();
        b.Property(x => x.Id).ValueGeneratedNever();            // = sap.Customer.Id
        b.Property(x => x.DisplayName).HasMaxLength(200);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.HasOne<SapCustomer>().WithOne().HasForeignKey<PrimaryCustomer>(x => x.Id);
    }
}

public class SecondaryCustomerConfig : IEntityTypeConfiguration<SecondaryCustomer>
{
    public void Configure(EntityTypeBuilder<SecondaryCustomer> b)
    {
        b.ToTable("SecondaryCustomer", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.ContactName).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Phone).HasMaxLength(40);
        b.HasIndex(x => new { x.PrimaryCustomerId, x.Name }).IsUnique();
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
    }
}

public class SecondaryCustomerOrderAccessConfig : IEntityTypeConfiguration<SecondaryCustomerOrderAccess>
{
    public void Configure(EntityTypeBuilder<SecondaryCustomerOrderAccess> b)
    {
        b.ToTable("SecondaryCustomerOrderAccess", "app");
        b.HasKey(x => new { x.SecondaryCustomerId, x.SalesOrderId });
        b.Property(x => x.GrantedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Tenant(x => x.PrimaryCustomerId);
        b.HasOne<SecondaryCustomer>().WithMany()
            .HasForeignKey(x => new { x.SecondaryCustomerId, x.PrimaryCustomerId })
            .HasPrincipalKey(s => new { s.Id, s.PrimaryCustomerId });
        b.HasOne<SapSalesOrder>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId });
        b.HasIndex(x => x.SalesOrderId);
    }
}

public class SecondaryCustomerShipToConfig : IEntityTypeConfiguration<SecondaryCustomerShipTo>
{
    public void Configure(EntityTypeBuilder<SecondaryCustomerShipTo> b)
    {
        b.ToTable("SecondaryCustomerShipTo", "app");
        b.HasKey(x => new { x.PrimaryCustomerId, x.ShipToCode });       // a ship-to belongs to one secondary customer
        b.Property(x => x.ShipToCode).HasMaxLength(100);
        b.Property(x => x.GrantedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Tenant(x => x.PrimaryCustomerId);
        b.HasOne<SecondaryCustomer>().WithMany()                          // the secondary must belong to the same primary
            .HasForeignKey(x => new { x.SecondaryCustomerId, x.PrimaryCustomerId })
            .HasPrincipalKey(s => new { s.Id, s.PrimaryCustomerId });
        b.HasIndex(x => x.SecondaryCustomerId);
    }
}

public class PortalRoleConfig : IEntityTypeConfiguration<PortalRole>
{
    public void Configure(EntityTypeBuilder<PortalRole> b)
    {
        b.ToTable("Role", "app");
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(200);
        b.HasIndex(x => x.Name).IsUnique();
        // Starter set; edit freely, nothing else depends on these specific rows.
        b.HasData(
            new PortalRole { Id = 1, Name = "Administrator", Description = "Full administrative access" },
            new PortalRole { Id = 2, Name = "InternalUser", Description = "Internal staff" },
            new PortalRole { Id = 3, Name = "Approver", Description = "Can approve as-built locks" },
            new PortalRole { Id = 4, Name = "CustomerUser", Description = "Primary or secondary customer user" },
            new PortalRole { Id = 5, Name = "Auditor", Description = "Read-only audit access to all records" });
    }
}

public class PortalUserConfig : IEntityTypeConfiguration<PortalUser>
{
    public void Configure(EntityTypeBuilder<PortalUser> b)
    {
        b.ToTable("User", "app", t => t.HasCheckConstraint("CK_User_TypeScope",
            "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) " +
            // a self-registered primary customer has no tenant until an administrator approves it and links the SAP customer
            "OR ([UserType]='PrimaryCustomer' AND [SecondaryCustomerId] IS NULL AND ([PrimaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved')) " +
            // a self-registered secondary customer names its primary customer at once; its SecondaryCustomer row is created on approval
            "OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND ([SecondaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved'))"));
        b.Audited();
        b.Property(x => x.UserName).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.DisplayName).HasMaxLength(200);
        b.Property(x => x.PasswordHash).HasMaxLength(500);
        b.Property(x => x.Mobile).HasMaxLength(20);
        b.Property(x => x.CompanyName).HasMaxLength(200);
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.Property(x => x.RegistrationStatus).HasDefaultValue(Models.Enums.RegistrationStatus.Approved); // existing accounts stay usable
        b.HasIndex(x => x.UserName).IsUnique();
        b.HasIndex(x => x.Email).IsUnique();
        b.HasIndex(x => x.Mobile).IsUnique().HasFilter("[Mobile] IS NOT NULL");
        b.HasIndex(x => x.RegistrationStatus);
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.PrimaryCustomerId);
        b.Tenant(x => x.PrimaryCustomerId);
        // A secondary user's secondary customer must belong to the same primary customer.
        b.HasOne<SecondaryCustomer>().WithMany()
            .HasForeignKey(x => new { x.SecondaryCustomerId, x.PrimaryCustomerId })
            .HasPrincipalKey(s => new { s.Id, s.PrimaryCustomerId })
            .IsRequired(false);
    }
}

public class PortalUserRoleConfig : IEntityTypeConfiguration<PortalUserRole>
{
    public void Configure(EntityTypeBuilder<PortalUserRole> b)
    {
        b.ToTable("UserRole", "app");
        b.HasKey(x => new { x.UserId, x.RoleId });
        b.Property(x => x.AssignedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<PortalRole>().WithMany().HasForeignKey(x => x.RoleId);
        b.HasIndex(x => x.RoleId);
    }
}

public class AsBuiltLockConfig : IEntityTypeConfiguration<AsBuiltLock>
{
    public void Configure(EntityTypeBuilder<AsBuiltLock> b)
    {
        b.ToTable("AsBuiltLock", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.HasIndex(x => x.SalesOrderId).IsUnique();
        b.HasOne<SapSalesOrder>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId });
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.LockedByUserId);
    }
}

public class AsBuiltApprovalConfig : IEntityTypeConfiguration<AsBuiltApproval>
{
    public void Configure(EntityTypeBuilder<AsBuiltApproval> b)
    {
        b.ToTable("AsBuiltApproval", "app", t => t.HasCheckConstraint("CK_AsBuiltApproval_Level", "[Level] > 0 AND [SubmissionNo] > 0"));
        b.Property(x => x.Comments).HasMaxLength(1000);
        b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<AsBuiltLock>().WithMany().HasForeignKey(x => x.AsBuiltLockId);
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ApproverUserId);
        b.HasIndex(x => new { x.AsBuiltLockId, x.SubmissionNo, x.Level }).IsUnique();
        b.HasIndex(x => new { x.ApproverUserId, x.Decision });
    }
}

