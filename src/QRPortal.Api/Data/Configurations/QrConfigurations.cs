using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

public class QrHeaderConfig : IEntityTypeConfiguration<QrHeader>
{
    public void Configure(EntityTypeBuilder<QrHeader> b)
    {
        b.ToTable("QrHeader", "app", t =>
        {
            t.HasCheckConstraint("CK_QrHeader_PanelCount", "[PanelCount] >= 0");
            // sales-order batch = order and line set; sales-order-less batch = neither (it is tied to the customer and FG only)
            t.HasCheckConstraint("CK_QrHeader_SourceShape",
                "([SourceType] = 'SalesOrder' AND [SalesOrderId] IS NOT NULL AND [SalesOrderLineId] IS NOT NULL) " +
                "OR ([SourceType] = 'SalesOrderLess' AND [SalesOrderId] IS NULL AND [SalesOrderLineId] IS NULL)");
        });
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.FgCode).HasMaxLength(50);
        b.HasOne<SapItem>().WithMany().HasForeignKey(x => x.ItemId).IsRequired(false);
        b.HasIndex(x => x.FgCode);
        b.Property(x => x.BatchCode).HasMaxLength(50);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.HasIndex(x => x.BatchCode).IsUnique();
        b.HasIndex(x => new { x.PrimaryCustomerId, x.SalesOrderId });
        b.HasIndex(x => x.SalesOrderLineId);
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
        b.HasOne<SapSalesOrder>().WithMany()                      // order must belong to the same tenant
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId }).IsRequired(false);   // null order = sales-order-less (not enforced)
        b.HasOne<SapSalesOrderLine>().WithMany()                  // line must belong to that order
            .HasForeignKey(x => new { x.SalesOrderLineId, x.SalesOrderId })
            .HasPrincipalKey(l => new { l.Id, l.SalesOrderId }).IsRequired(false);
    }
}

public class QrPanelConfig : IEntityTypeConfiguration<QrPanel>
{
    public void Configure(EntityTypeBuilder<QrPanel> b)
    {
        b.ToTable("QrPanel", "app", t => t.HasCheckConstraint("CK_QrPanel_Sequence", "[SequenceNo] > 0"));
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.QrCode).HasMaxLength(20);
        b.Property(x => x.QrToken).HasMaxLength(64);
        b.Property(x => x.PanelCode).HasMaxLength(100);
        b.HasIndex(x => x.QrCode).IsUnique();
        b.HasIndex(x => x.QrToken).IsUnique();                     // scan lookup path
        b.HasIndex(x => x.PanelCode).IsUnique().HasFilter("[PanelCode] IS NOT NULL");   // a panel id is never issued twice
        b.HasOne<QrGenerationRun>().WithMany().HasForeignKey(x => x.GenerationRunId).IsRequired(false);
        b.HasIndex(x => x.GenerationRunId);
        b.Property(x => x.InvalidatedReason).HasMaxLength(300);
        b.HasOne<SapDeliveryNoteLine>().WithMany().HasForeignKey(x => x.DeliveryNoteLineId).IsRequired(false).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => new { x.DeliveryNoteLineId, x.DeliverySequence }).IsUnique().HasFilter("[DeliveryNoteLineId] IS NOT NULL");   // one panel per delivered unit
        b.HasIndex(x => new { x.QrHeaderId, x.SequenceNo }).IsUnique();
        b.HasIndex(x => new { x.PrimaryCustomerId, x.Status });
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
        b.HasAlternateKey(x => new { x.Id, x.QrHeaderId });
        b.HasOne<QrHeader>().WithMany()
            .HasForeignKey(x => new { x.QrHeaderId, x.PrimaryCustomerId })
            .HasPrincipalKey(h => new { h.Id, h.PrimaryCustomerId });
    }
}

public class DocumentTypeConfig : IEntityTypeConfiguration<DocumentType>
{
    public void Configure(EntityTypeBuilder<DocumentType> b)
    {
        b.ToTable("DocumentType", "app");
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Name).IsUnique();
        // The four QR document folders required by the FRD (section 8).
        b.HasData(
            new DocumentType { Id = 1, Name = "As-built Drawings" },
            new DocumentType { Id = 2, Name = "ITRs" },
            new DocumentType { Id = 3, Name = "MOMs" },
            new DocumentType { Id = 4, Name = "Warranty Certificate" });
    }
}

public class DocumentConfig : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("Document", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.HasOne<DocumentType>().WithMany().HasForeignKey(x => x.DocumentTypeId);
        b.HasIndex(x => new { x.PrimaryCustomerId, x.DocumentTypeId });
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
    }
}

public class DocumentVersionConfig : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> b)
    {
        b.ToTable("DocumentVersion", "app", t => t.HasCheckConstraint("CK_DocumentVersion_No", "[VersionNo] > 0"));
        b.Property(x => x.FileName).HasMaxLength(260);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.StoragePath).HasMaxLength(500);
        b.Property(x => x.Sha256).HasColumnType("binary(32)");
        b.Property(x => x.ChangeNote).HasMaxLength(500);
        b.Property(x => x.UploadedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId);
        b.HasIndex(x => new { x.DocumentId, x.VersionNo }).IsUnique();
        b.HasIndex(x => x.DocumentId).IsUnique().HasFilter("[IsCurrent] = 1")   // exactly one current version
            .HasDatabaseName("UX_DocumentVersion_OneCurrent");
        b.HasAlternateKey(x => new { x.Id, x.DocumentId });
    }
}

public class QrDocumentMapConfig : IEntityTypeConfiguration<QrDocumentMap>
{
    public void Configure(EntityTypeBuilder<QrDocumentMap> b)
    {
        b.ToTable("QrDocumentMap", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.HasOne<QrHeader>().WithMany()
            .HasForeignKey(x => new { x.QrHeaderId, x.PrimaryCustomerId })
            .HasPrincipalKey(h => new { h.Id, h.PrimaryCustomerId });
        b.HasOne<QrPanel>().WithMany()                              // panel in same tenant
            .HasForeignKey(x => new { x.QrPanelId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId }).IsRequired(false);
        b.HasOne<QrPanel>().WithMany()                              // panel belongs to the mapped batch
            .HasForeignKey(x => new { x.QrPanelId, x.QrHeaderId })
            .HasPrincipalKey(p => new { p.Id, p.QrHeaderId }).IsRequired(false);
        b.HasOne<Document>().WithMany()
            .HasForeignKey(x => new { x.DocumentId, x.PrimaryCustomerId })
            .HasPrincipalKey(d => new { d.Id, d.PrimaryCustomerId });
        b.HasOne<DocumentVersion>().WithMany()                      // pinned version belongs to the document
            .HasForeignKey(x => new { x.PinnedVersionId, x.DocumentId })
            .HasPrincipalKey(v => new { v.Id, v.DocumentId }).IsRequired(false);
        // NULL panel = batch-wide mapping, so NULLs must take part in uniqueness (no auto-filter).
        b.HasIndex(x => new { x.QrHeaderId, x.QrPanelId, x.DocumentId }).IsUnique().HasFilter(null);
        b.HasIndex(x => x.DocumentId);
        b.HasIndex(x => x.QrPanelId);
    }
}

public class DispatchAdviceConfig : IEntityTypeConfiguration<DispatchAdvice>
{
    public void Configure(EntityTypeBuilder<DispatchAdvice> b)
    {
        b.ToTable("DispatchAdvice", "app");
        b.Audited();
        b.Tenant(x => x.PrimaryCustomerId);
        b.Property(x => x.AdviceNo).HasMaxLength(50);
        b.Property(x => x.VehicleNo).HasMaxLength(30);
        b.Property(x => x.TransporterName).HasMaxLength(200);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.HasIndex(x => x.AdviceNo).IsUnique();
        b.HasIndex(x => new { x.PrimaryCustomerId, x.DispatchDate });
        b.HasIndex(x => x.SalesOrderId);
        b.HasIndex(x => x.DeliveryNoteId);
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });
        b.HasOne<SapSalesOrder>().WithMany()
            .HasForeignKey(x => new { x.SalesOrderId, x.PrimaryCustomerId })
            .HasPrincipalKey(o => new { o.Id, o.CustomerId });
        b.HasOne<SapDeliveryNote>().WithMany()
            .HasForeignKey(x => new { x.DeliveryNoteId, x.PrimaryCustomerId })
            .HasPrincipalKey(d => new { d.Id, d.CustomerId }).IsRequired(false);
    }
}

public class DispatchAdviceLineConfig : IEntityTypeConfiguration<DispatchAdviceLine>
{
    public void Configure(EntityTypeBuilder<DispatchAdviceLine> b)
    {
        b.ToTable("DispatchAdviceLine", "app", t => t.HasCheckConstraint("CK_DispatchAdviceLine_Qty", "[Quantity] > 0"));
        b.Tenant(x => x.PrimaryCustomerId);
        b.HasOne<DispatchAdvice>().WithMany()
            .HasForeignKey(x => new { x.DispatchAdviceId, x.PrimaryCustomerId })
            .HasPrincipalKey(a => new { a.Id, a.PrimaryCustomerId });
        b.HasOne<SapSalesOrderLine>().WithMany().HasForeignKey(x => x.SalesOrderLineId);
        b.HasOne<QrPanel>().WithMany()
            .HasForeignKey(x => new { x.QrPanelId, x.PrimaryCustomerId })
            .HasPrincipalKey(p => new { p.Id, p.PrimaryCustomerId }).IsRequired(false);
        b.HasAlternateKey(x => new { x.Id, x.PrimaryCustomerId });   // lets DispatchAdvicePanel prove same-tenant allocation
        b.HasIndex(x => x.DispatchAdviceId);
        b.HasIndex(x => x.SalesOrderLineId);
        b.HasIndex(x => new { x.DispatchAdviceId, x.QrPanelId }).IsUnique().HasFilter("[QrPanelId] IS NOT NULL");
    }
}

