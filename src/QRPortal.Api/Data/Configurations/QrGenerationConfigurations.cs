using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

// Module 2 - automatic QR generation tables. See docs/MODULE2-QR-GENERATION-ARCHITECTURE.md section 4.

public class QrGenerationRunConfig : IEntityTypeConfiguration<QrGenerationRun>
{
    public void Configure(EntityTypeBuilder<QrGenerationRun> b)
    {
        b.ToTable("QrGenerationRun", "app", t =>
        {
            t.HasCheckConstraint("CK_QrGenerationRun_Counts", "[RequestedPanels] >= 0 AND [CreatedPanels] >= 0 AND [SkippedExisting] >= 0");
            // FRD: sales-order-less QR needs a reason, kept in the generation history
            t.HasCheckConstraint("CK_QrGenerationRun_SoLessReason",
                "[Trigger] <> 'SalesOrderLess' OR ([Reason] IS NOT NULL AND LEN(LTRIM(RTRIM([Reason]))) >= 5)");
        });
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.RunKey).HasMaxLength(200);
        b.Property(x => x.FgCode).HasMaxLength(50);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.Error).HasMaxLength(2000);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.Property(x => x.StartedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.RunKey).IsUnique();
        b.HasIndex(x => new { x.SalesOrderId, x.SalesOrderLineId });
        b.HasIndex(x => new { x.Status, x.StartedAtUtc });
        b.HasIndex(x => new { x.PrimaryCustomerId, x.StartedAtUtc });
        b.HasOne<SapSalesOrder>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId }).IsRequired(false);
        b.HasOne<SapSalesOrderLine>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderLineId, x.SalesOrderId })
            .HasPrincipalKey(l => new { l.Id, l.SalesOrderId }).IsRequired(false);
        b.HasOne<SpecialApproval>().WithMany().HasForeignKey(x => x.SpecialApprovalId).IsRequired(false);
        b.HasOne<AsBuiltLock>().WithMany().HasForeignKey(x => x.AsBuiltLockId).IsRequired(false);
    }
}

public class QrPanelHistoryConfig : IEntityTypeConfiguration<QrPanelHistory>
{
    public void Configure(EntityTypeBuilder<QrPanelHistory> b)
    {
        b.ToTable("QrPanelHistory", "log", t => t.HasTrigger("TR_QrPanelHistory_AppendOnly"));
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.OccurredAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<QrPanel>().WithMany()
            .HasForeignKey(x => new { x.QrPanelId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId });
        b.HasOne<QrGenerationRun>().WithMany().HasForeignKey(x => x.GenerationRunId).IsRequired(false);
        b.HasOne<QrPrintBatch>().WithMany().HasForeignKey(x => x.PrintBatchId).IsRequired(false);
        b.HasOne<DispatchAdvice>().WithMany().HasForeignKey(x => x.DispatchAdviceId).IsRequired(false);
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActorUserId).IsRequired(false);
        b.HasIndex(x => new { x.QrPanelId, x.OccurredAtUtc });
        b.HasIndex(x => x.GenerationRunId);
    }
}

public class FgPanelSequenceConfig : IEntityTypeConfiguration<FgPanelSequence>
{
    public void Configure(EntityTypeBuilder<FgPanelSequence> b)
    {
        b.ToTable("FgPanelSequence", "app", t => t.HasCheckConstraint("CK_FgPanelSequence_LastNo", "[LastNo] >= 0"));
        b.HasKey(x => x.FgCode);
        b.Property(x => x.FgCode).HasMaxLength(50);
        b.Property(x => x.UpdatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public class DispatchAdvicePanelConfig : IEntityTypeConfiguration<DispatchAdvicePanel>
{
    public void Configure(EntityTypeBuilder<DispatchAdvicePanel> b)
    {
        b.ToTable("DispatchAdvicePanel", "app", t => t.HasCheckConstraint("CK_DispatchAdvicePanel_Seq", "[LineSeq] > 0"));
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.AllocatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<DispatchAdviceLine>().WithMany()                    // same tenant as the advice line
            .HasForeignKey(x => new { x.DispatchAdviceLineId, x.PrimaryCustomerId })
            .HasPrincipalKey(l => new { l.Id, l.PrimaryCustomerId });
        b.HasOne<QrPanel>().WithMany()                               // same tenant as the panel
            .HasForeignKey(x => new { x.QrPanelId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId });
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.AllocatedByUserId).IsRequired(false);
        // A panel is on at most one active advice; a line numbers its panels once (concurrent allocation cannot duplicate).
        b.HasIndex(x => x.QrPanelId).IsUnique().HasFilter("[ReleasedAtUtc] IS NULL").HasDatabaseName("UX_DispatchAdvicePanel_ActivePanel");
        b.HasIndex(x => new { x.DispatchAdviceLineId, x.LineSeq }).IsUnique().HasFilter("[ReleasedAtUtc] IS NULL")
            .HasDatabaseName("UX_DispatchAdvicePanel_ActiveLineSeq");
        b.HasIndex(x => x.DispatchAdviceLineId);
    }
}

public class SpecialApprovalConfig : IEntityTypeConfiguration<SpecialApproval>
{
    public void Configure(EntityTypeBuilder<SpecialApproval> b)
    {
        b.ToTable("SpecialApproval", "app", t => t.HasCheckConstraint("CK_SpecialApproval_Reason", "LEN(LTRIM(RTRIM([Reason]))) >= 5"));
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.FgCode).HasMaxLength(50);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.ApprovedByName).HasMaxLength(150);
        b.Property(x => x.ApprovedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<SapSalesOrder>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId });
        b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ApprovedByUserId).IsRequired(false);
        b.HasIndex(x => new { x.SalesOrderId, x.FgCode });
        // one open approval per order and FG code
        b.HasIndex(x => new { x.SalesOrderId, x.FgCode }).IsUnique().HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_SpecialApproval_OneActive");
    }
}

public class SapEventInboxConfig : IEntityTypeConfiguration<SapEventInbox>
{
    public void Configure(EntityTypeBuilder<SapEventInbox> b)
    {
        b.ToTable("SapEventInbox", "app");
        b.Property(x => x.EventKey).HasMaxLength(100);
        b.Property(x => x.PayloadHash).HasColumnType("binary(32)");
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.Property(x => x.ReceivedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.EventKey).IsUnique();                      // a repeated SAP event is ignored
        b.HasIndex(x => new { x.Status, x.NextAttemptAtUtc });
    }
}

public class QrPrintBatchConfig : IEntityTypeConfiguration<QrPrintBatch>
{
    public void Configure(EntityTypeBuilder<QrPrintBatch> b)
    {
        b.ToTable("QrPrintBatch", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.BatchNo).HasMaxLength(30);
        b.Property(x => x.Layout).HasMaxLength(100);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.HasIndex(x => x.BatchNo).IsUnique();
        b.HasIndex(x => new { x.PrimaryCustomerId, x.Status });
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
    }
}

public class QrPrintBatchItemConfig : IEntityTypeConfiguration<QrPrintBatchItem>
{
    public void Configure(EntityTypeBuilder<QrPrintBatchItem> b)
    {
        b.ToTable("QrPrintBatchItem", "app", t => t.HasCheckConstraint("CK_QrPrintBatchItem_No", "[ItemNo] > 0"));
        b.Tenant(x => x.PrimaryCustomerId);
        b.HasOne<QrPrintBatch>().WithMany()
            .HasForeignKey(x => new { x.PrintBatchId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId });
        b.HasOne<QrPanel>().WithMany()
            .HasForeignKey(x => new { x.QrPanelId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId });
        b.HasIndex(x => new { x.PrintBatchId, x.QrPanelId }).IsUnique();   // a panel appears once per batch
        b.HasIndex(x => new { x.PrintBatchId, x.ItemNo }).IsUnique();
        b.HasIndex(x => x.QrPanelId);
    }
}
