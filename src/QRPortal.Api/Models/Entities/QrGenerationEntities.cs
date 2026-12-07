using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Models.Entities;

// Module 2 - automatic QR generation. Design: docs/MODULE2-QR-GENERATION-ARCHITECTURE.md (decision B: QR before dispatch advice).

/// <summary>One generation attempt: idempotency key, basis (as-built / special approval) and outcome. CreatedByUserId null = system.</summary>
public class QrGenerationRun : AuditedEntity
{
    public long Id { get; set; }
    /// <summary>Unique per request, e.g. line + trigger + target total, or the client request id for sales-order-less.</summary>
    public string RunKey { get; set; } = "";
    public QrRunTrigger Trigger { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int? SalesOrderId { get; set; }
    public int? SalesOrderLineId { get; set; }
    public string FgCode { get; set; } = "";
    public ApprovalBasis Basis { get; set; }
    public int? SpecialApprovalId { get; set; }
    public int? AsBuiltLockId { get; set; }
    public QrRunStatus Status { get; set; } = QrRunStatus.Started;
    public int RequestedPanels { get; set; }
    public int CreatedPanels { get; set; }
    public int SkippedExisting { get; set; }
    /// <summary>Mandatory for sales-order-less runs (CHECK constraint).</summary>
    public string? Reason { get; set; }
    public string? Error { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

/// <summary>Append-only lifecycle and generation history per panel (schema "log", protected by a trigger).</summary>
public class QrPanelHistory
{
    public long Id { get; set; }
    public long QrPanelId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public QrHistoryEvent Event { get; set; }
    public PanelStatus? FromStatus { get; set; }
    public PanelStatus? ToStatus { get; set; }
    public long? GenerationRunId { get; set; }
    public int? PrintBatchId { get; set; }
    public int? DispatchAdviceId { get; set; }
    public int? ActorUserId { get; set; }
    public ActorKind ActorKind { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? Note { get; set; }
}

/// <summary>Per-FG panel counter: panel ids are numbered from here, inside the generation transaction (rolls back with it, so no gaps).</summary>
public class FgPanelSequence
{
    public string FgCode { get; set; } = "";
    public int LastNo { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Allocation of a pre-generated panel to a dispatch-advice line. Active while ReleasedAtUtc is null.</summary>
public class DispatchAdvicePanel
{
    public long Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int DispatchAdviceLineId { get; set; }
    public long QrPanelId { get; set; }
    public int LineSeq { get; set; }
    public DateTime AllocatedAtUtc { get; set; }
    public int? AllocatedByUserId { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
}

/// <summary>Management approval to generate/dispatch without a locked as-built, per sales order and FG code.</summary>
public class SpecialApproval : AuditedEntity
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int SalesOrderId { get; set; }
    public string FgCode { get; set; } = "";
    public string Reason { get; set; } = "";
    public int? ApprovedByUserId { get; set; }
    public string ApprovedByName { get; set; } = "";
    public DateTime ApprovedAtUtc { get; set; }
    public SpecialApprovalStatus Status { get; set; } = SpecialApprovalStatus.Active;
    public DateTime? ClosedAtUtc { get; set; }
}

/// <summary>Idempotent intake of SAP events (dispatch advice allocation). EventKey is unique, so a repeated event is ignored.</summary>
public class SapEventInbox
{
    public long Id { get; set; }
    public string EventKey { get; set; } = "";
    public SapObjectType ObjectType { get; set; }
    public int DocEntry { get; set; }
    public int? LineNum { get; set; }
    public byte[]? PayloadHash { get; set; }
    public InboxStatus Status { get; set; } = InboxStatus.Received;
    public int Attempts { get; set; }
    public DateTime? NextAttemptAtUtc { get; set; }
    public string? LastError { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Sticker print preparation: an immutable list of panels to print (the printing module itself is not built yet).</summary>
public class QrPrintBatch : AuditedEntity
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public string BatchNo { get; set; } = "";
    public PrintBatchStatus Status { get; set; } = PrintBatchStatus.Prepared;
    public string? Layout { get; set; }
    public string? Remarks { get; set; }
}

public class QrPrintBatchItem
{
    public long Id { get; set; }
    public int PrintBatchId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public long QrPanelId { get; set; }
    public int ItemNo { get; set; }
    public bool IsReprint { get; set; }
    public DateTime? PrintedAtUtc { get; set; }
}
