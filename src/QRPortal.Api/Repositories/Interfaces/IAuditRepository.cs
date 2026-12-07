using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Repositories.Interfaces;

public interface IAuditRepository
{
    Task AddAsync(AuditLog entry, CancellationToken ct);
}
