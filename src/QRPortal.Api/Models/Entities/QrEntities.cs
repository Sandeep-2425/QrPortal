using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Models.Entities;

public class QrHeader : AuditedEntity                   // one QR batch: one sales-order line, or one sales-order-less request
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public QrOrigin SourceType { get; set; } = QrOrigin.SalesOrder;
    /// <summary>Null only for sales-order-less batches (CHECK constraint ties both columns to SourceType).</summary>
    public int? SalesOrderId { get; set; }
    public int? SalesOrderLineId { get; set; }
    /// <summary>The FG code = SAP ItemCode. Kept as the SAP key so numbering works even if the item is not mirrored yet.</summary>
    public string FgCode { get; set; } = "";
    public int? ItemId { get; set; }                     // sap.Item when mirrored
    public string BatchCode { get; set; } = "";
    public QrBatchStatus Status { get; set; } = QrBatchStatus.Draft;
    public int PanelCount { get; set; }
    public string? Remarks { get; set; }
}

public class QrPanel : AuditedEntity                    // one physical panel / QR label
{
    public long Id { get; set; }
    public int QrHeaderId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int SequenceNo { get; set; }
    public string QrCode { get; set; } = "";             // short human-readable code
    public string QrToken { get; set; } = "";            // unguessable value embedded in the QR URL
    public string? PanelCode { get; set; }
    public PanelStatus Status { get; set; } = PanelStatus.Generated;
    /// <summary>The run that created this panel; null for panels made before the generation-run log existed.</summary>
    public long? GenerationRunId { get; set; }
    /// <summary>The SAP delivery line this panel was generated for (one panel per delivered unit); null only for panels made before delivery-based generation.</summary>
    public int? DeliveryNoteLineId { get; set; }
    /// <summary>1..n within the delivery line; with the delivery line it is unique, so a delivered unit can never get two panels.</summary>
    public int? DeliverySequence { get; set; }
    /// <summary>Set when the panel was invalidated (Voided), e.g. because its delivery was cancelled in SAP. The row is never deleted.</summary>
    public DateTime? InvalidatedAtUtc { get; set; }
    public string? InvalidatedReason { get; set; }
}

public class DocumentType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Document : AuditedEntity                   // logical document; content lives in versions
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int DocumentTypeId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsDeleted { get; set; }                  // soft delete; history must stay traceable
}

public class DocumentVersion
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public int VersionNo { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public string StoragePath { get; set; } = "";        // file stays outside SQL; DB holds the pointer
    public byte[] Sha256 { get; set; } = new byte[32];
    public bool IsCurrent { get; set; }
    public string? ChangeNote { get; set; }
    public int? UploadedByUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}

public class QrDocumentMap : AuditedEntity              // document attached to a whole batch, or one panel
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int QrHeaderId { get; set; }
    public long? QrPanelId { get; set; }                 // null = applies to every panel of the batch
    public int DocumentId { get; set; }
    public int? PinnedVersionId { get; set; }            // null = always the current version
    public bool IsVisibleToCustomer { get; set; } = true;
    public int SortOrder { get; set; }
}

public class DispatchAdvice : AuditedEntity             // QRPortal-managed dispatch record
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public string AdviceNo { get; set; } = "";
    public int SalesOrderId { get; set; }
    public int? DeliveryNoteId { get; set; }             // SAP delivery that fulfils it, once it exists
    public DateOnly DispatchDate { get; set; }
    public string? VehicleNo { get; set; }
    public string? TransporterName { get; set; }
    public DispatchStatus Status { get; set; } = DispatchStatus.Draft;
    public string? Remarks { get; set; }
}

public class DispatchAdviceLine
{
    public int Id { get; set; }
    public int DispatchAdviceId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int SalesOrderLineId { get; set; }
    public long? QrPanelId { get; set; }
    public decimal Quantity { get; set; }
}
