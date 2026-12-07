using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

// Schema "log": append-only history. log.AuditLog is additionally protected by a database trigger
// (created in the migration) that rejects UPDATE and DELETE.

public class QrScanLogConfig : IEntityTypeConfiguration<QrScanLog>
{
    public void Configure(EntityTypeBuilder<QrScanLog> b)
    {
        b.ToTable("QrScanLog", "log");
        b.Property(x => x.ScannedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.ScannedToken).HasMaxLength(100);      // app must truncate hostile input
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.Property(x => x.UserAgent).HasMaxLength(512);
        b.HasOne<QrPanel>().WithMany().HasForeignKey(x => x.QrPanelId);
        b.HasOne<PrimaryCustomer>().WithMany().HasForeignKey(x => x.PrimaryCustomerId);
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId);
        b.HasIndex(x => new { x.QrPanelId, x.ScannedAtUtc });
        b.HasIndex(x => new { x.PrimaryCustomerId, x.ScannedAtUtc });
        b.HasIndex(x => x.ScannedAtUtc);
    }
}

public class DocumentAccessLogConfig : IEntityTypeConfiguration<DocumentAccessLog>
{
    public void Configure(EntityTypeBuilder<DocumentAccessLog> b)
    {
        b.ToTable("DocumentAccessLog", "log");
        b.Property(x => x.AccessedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.Property(x => x.UserAgent).HasMaxLength(512);
        b.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId);
        b.HasOne<DocumentVersion>().WithMany().HasForeignKey(x => x.DocumentVersionId);
        b.HasOne<PrimaryCustomer>().WithMany().HasForeignKey(x => x.PrimaryCustomerId);
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<QrPanel>().WithMany().HasForeignKey(x => x.QrPanelId);
        b.HasIndex(x => new { x.DocumentId, x.AccessedAtUtc });
        b.HasIndex(x => new { x.PrimaryCustomerId, x.AccessedAtUtc });
        b.HasIndex(x => new { x.UserId, x.AccessedAtUtc });
    }
}

public class AuditLogConfig : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        // No foreign keys on purpose: audit rows are snapshots and must outlive whatever they describe.
        b.ToTable("AuditLog", "log", t => t.HasTrigger("TR_AuditLog_AppendOnly"));
        b.Property(x => x.OccurredAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UserName).HasMaxLength(100);
        b.Property(x => x.EntityName).HasMaxLength(100);
        b.Property(x => x.EntityId).HasMaxLength(64);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.HasIndex(x => new { x.EntityName, x.EntityId });
        b.HasIndex(x => x.OccurredAtUtc);
        b.HasIndex(x => new { x.PrimaryCustomerId, x.OccurredAtUtc });
        b.HasIndex(x => new { x.UserId, x.OccurredAtUtc });
    }
}

public class SapSyncRunConfig : IEntityTypeConfiguration<SapSyncRun>
{
    public void Configure(EntityTypeBuilder<SapSyncRun> b)
    {
        b.ToTable("SapSyncRun", "log");
        b.Property(x => x.StartedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.TriggeredBy).HasMaxLength(100);
        b.Property(x => x.ErrorSummary).HasMaxLength(2000);
        b.HasIndex(x => new { x.ObjectType, x.StartedAtUtc });
        // At most one running sync per object type: concurrent runs cannot double-process the same documents.
        b.HasIndex(x => x.ObjectType).IsUnique().HasFilter("[Status] = 'Running'")
            .HasDatabaseName("UX_SapSyncRun_OneRunningPerType");
    }
}

public class SapSyncItemLogConfig : IEntityTypeConfiguration<SapSyncItemLog>
{
    public void Configure(EntityTypeBuilder<SapSyncItemLog> b)
    {
        b.ToTable("SapSyncItemLog", "log");
        b.Property(x => x.SapKey).HasMaxLength(50);
        b.Property(x => x.Message).HasMaxLength(2000);
        b.Property(x => x.LoggedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<SapSyncRun>().WithMany().HasForeignKey(x => x.SyncRunId);
        b.HasIndex(x => x.SyncRunId);
        b.HasIndex(x => new { x.ObjectType, x.SapKey });
    }
}
