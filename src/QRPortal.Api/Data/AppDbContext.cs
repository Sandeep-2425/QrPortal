using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Data;

/// <summary>
/// EF Core context for the QRPortal database. Three schemas keep ownership explicit:
/// sap = mirror of SAP B1 data (written only by sync), app = QRPortal-managed data, log = append-only history.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // sap
    public DbSet<SapCustomer> SapCustomers => Set<SapCustomer>();
    public DbSet<SapItemGroup> SapItemGroups => Set<SapItemGroup>();
    public DbSet<SapItem> SapItems => Set<SapItem>();
    public DbSet<SapSalesOrder> SapSalesOrders => Set<SapSalesOrder>();
    public DbSet<SapSalesOrderLine> SapSalesOrderLines => Set<SapSalesOrderLine>();
    public DbSet<SapDeliveryNote> SapDeliveryNotes => Set<SapDeliveryNote>();
    public DbSet<SapDeliveryNoteLine> SapDeliveryNoteLines => Set<SapDeliveryNoteLine>();

    // app
    public DbSet<PrimaryCustomer> PrimaryCustomers => Set<PrimaryCustomer>();
    public DbSet<SecondaryCustomer> SecondaryCustomers => Set<SecondaryCustomer>();
    public DbSet<SecondaryCustomerOrderAccess> SecondaryCustomerOrderAccesses => Set<SecondaryCustomerOrderAccess>();
    public DbSet<SecondaryCustomerShipTo> SecondaryCustomerShipTos => Set<SecondaryCustomerShipTo>();
    public DbSet<PortalRole> Roles => Set<PortalRole>();
    public DbSet<PortalUser> Users => Set<PortalUser>();
    public DbSet<PortalUserRole> UserRoles => Set<PortalUserRole>();
    public DbSet<AsBuiltLock> AsBuiltLocks => Set<AsBuiltLock>();
    public DbSet<AsBuiltApproval> AsBuiltApprovals => Set<AsBuiltApproval>();
    public DbSet<QrHeader> QrHeaders => Set<QrHeader>();
    public DbSet<QrPanel> QrPanels => Set<QrPanel>();
    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<QrDocumentMap> QrDocumentMaps => Set<QrDocumentMap>();
    public DbSet<DispatchAdvice> DispatchAdvices => Set<DispatchAdvice>();
    public DbSet<DispatchAdviceLine> DispatchAdviceLines => Set<DispatchAdviceLine>();
    public DbSet<QrGenerationRun> QrGenerationRuns => Set<QrGenerationRun>();
    public DbSet<FgPanelSequence> FgPanelSequences => Set<FgPanelSequence>();
    public DbSet<DispatchAdvicePanel> DispatchAdvicePanels => Set<DispatchAdvicePanel>();
    public DbSet<SpecialApproval> SpecialApprovals => Set<SpecialApproval>();
    public DbSet<SapEventInbox> SapEventInboxes => Set<SapEventInbox>();
    public DbSet<QrPrintBatch> QrPrintBatches => Set<QrPrintBatch>();
    public DbSet<QrPrintBatchItem> QrPrintBatchItems => Set<QrPrintBatchItem>();

    // log
    public DbSet<QrPanelHistory> QrPanelHistories => Set<QrPanelHistory>();
    public DbSet<QrScanLog> QrScanLogs => Set<QrScanLog>();
    public DbSet<DocumentAccessLog> DocumentAccessLogs => Set<DocumentAccessLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SapSyncRun> SapSyncRuns => Set<SapSyncRun>();
    public DbSet<SapSyncItemLog> SapSyncItemLogs => Set<SapSyncItemLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<decimal>().HavePrecision(19, 6);           // SAP's own quantity/amount precision
        c.Properties<PortalUserType>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<RegistrationStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<AsBuiltStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<ApprovalDecision>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<QrBatchStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<PanelStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<DispatchStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<ScanResult>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<DocumentAction>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<AccessResult>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<AuditAction>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<SapObjectType>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<SyncMode>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<SyncStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<SyncOutcome>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<QrOrigin>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<QrRunTrigger>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<QrRunStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<ApprovalBasis>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<SpecialApprovalStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<QrHistoryEvent>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<ActorKind>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<InboxStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
        c.Properties<PrintBatchStatus>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Module 2: global QR code number ("QR" + 10 digits). A sequence needs no lock; gaps are acceptable for QR code ids.
        // The migration restarts it above the highest existing code.
        modelBuilder.HasSequence<long>("QrCodeNo", "app").StartsAt(1).IncrementsBy(1);

        // Never cascade: deleting a parent must fail loudly rather than silently remove history.
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        base.OnModelCreating(modelBuilder);
    }
}
