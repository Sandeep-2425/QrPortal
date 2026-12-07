namespace QRPortal.Api.Models.Entities;

/// <summary>Base for QRPortal-managed (schema "app") rows: who/when plus optimistic concurrency.</summary>
public abstract class AuditedEntity
{
    public DateTime CreatedAtUtc { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public int? UpdatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// Base for rows mirrored from SAP B1 (schema "sap"). These are written ONLY by the sync process.
/// SourceHash (SHA-256 of the mapped SAP payload) lets the sync skip unchanged documents.
/// </summary>
public abstract class SapSourcedEntity
{
    public int Id { get; set; }
    public DateTime SyncedAtUtc { get; set; }
    public long? LastSyncRunId { get; set; }
    public byte[] SourceHash { get; set; } = new byte[32];
    /// <summary>SAP UpdateDate/UpdateTime of the source row, used as the incremental-sync watermark.</summary>
    public DateTime? SapUpdatedAt { get; set; }
}
