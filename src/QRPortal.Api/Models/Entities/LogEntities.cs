using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Models.Entities;

// Schema "log": append-only records. No cascading deletes, no updates.

public class QrScanLog
{
    public long Id { get; set; }
    public DateTime ScannedAtUtc { get; set; }
    public long? QrPanelId { get; set; }                 // null when the scanned token matched nothing
    public int? PrimaryCustomerId { get; set; }
    public string ScannedToken { get; set; } = "";       // exactly what was presented
    public int? UserId { get; set; }
    public ScanResult Result { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public class DocumentAccessLog
{
    public long Id { get; set; }
    public DateTime AccessedAtUtc { get; set; }
    public int DocumentId { get; set; }
    public int? DocumentVersionId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public int? UserId { get; set; }
    public long? QrPanelId { get; set; }
    public DocumentAction Action { get; set; }
    public AccessResult Result { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }                // snapshot: survives user deletion/rename
    public int? PrimaryCustomerId { get; set; }
    public AuditAction Action { get; set; }
    public string EntityName { get; set; } = "";
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }               // JSON
    public string? NewValues { get; set; }               // JSON
    public string? CorrelationId { get; set; }
    public string? IpAddress { get; set; }
}

public class SapSyncRun
{
    public long Id { get; set; }
    public SapObjectType ObjectType { get; set; }
    public SyncMode Mode { get; set; }
    public SyncStatus Status { get; set; } = SyncStatus.Running;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? TriggeredBy { get; set; }
    public DateTime? WatermarkFrom { get; set; }
    public DateTime? WatermarkTo { get; set; }
    public int RecordsFetched { get; set; }
    public int RecordsInserted { get; set; }
    public int RecordsUpdated { get; set; }
    public int RecordsUnchanged { get; set; }
    public int RecordsFailed { get; set; }
    public string? ErrorSummary { get; set; }
}

public class SapSyncItemLog                              // per-document detail; Unchanged is not logged
{
    public long Id { get; set; }
    public long SyncRunId { get; set; }
    public SapObjectType ObjectType { get; set; }
    public string SapKey { get; set; } = "";             // DocEntry, or CardCode / ItemCode
    public SyncOutcome Outcome { get; set; }
    public string? Message { get; set; }
    public DateTime LoggedAtUtc { get; set; }
}
