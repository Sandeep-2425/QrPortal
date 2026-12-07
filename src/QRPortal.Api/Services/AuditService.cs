using System.Text.Json;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public sealed class AuditService(IAuditRepository repository, ICurrentUser current, TimeProvider time) : IAuditService
{
    public Task LogAsync(AuditAction action, string entityName, string? entityId, int? userId, string? userName,
        int? primaryCustomerId = null, object? oldValues = null, object? newValues = null, CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            OccurredAtUtc = time.GetUtcNow().UtcDateTime,
            UserId = userId,
            UserName = Trim(userName, 100),
            PrimaryCustomerId = primaryCustomerId,
            Action = action,
            EntityName = entityName,
            EntityId = Trim(entityId, 64),
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
            CorrelationId = Trim(current.CorrelationId, 64),
            IpAddress = Trim(current.IpAddress, 45),
        };
        return repository.AddAsync(entry, ct);
    }

    private static string? Trim(string? s, int max) => s is { Length: > 0 } && s.Length > max ? s[..max] : s;
}
