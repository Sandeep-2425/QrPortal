using QRPortal.Api.Data;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Repositories.Interfaces;

namespace QRPortal.Api.Repositories;

public sealed class AuditRepository(AppDbContext db) : IAuditRepository
{
    public async Task AddAsync(AuditLog entry, CancellationToken ct)
    {
        db.AuditLogs.Add(entry);
        await db.SaveChangesAsync(ct);
        db.Entry(entry).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
    }
}
