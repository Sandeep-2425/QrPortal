using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services.Interfaces;

public interface IAuditService
{
    /// <summary>Appends a row to log.AuditLog. IP and correlation id come from the current request.</summary>
    Task LogAsync(AuditAction action, string entityName, string? entityId, int? userId, string? userName,
        int? primaryCustomerId = null, object? oldValues = null, object? newValues = null, CancellationToken ct = default);
}
