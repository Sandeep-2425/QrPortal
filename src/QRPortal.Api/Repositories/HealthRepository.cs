using QRPortal.Api.Data;
using QRPortal.Api.Repositories.Interfaces;

namespace QRPortal.Api.Repositories;

public sealed class HealthRepository(AppDbContext db, ILogger<HealthRepository> logger) : IHealthRepository
{
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Includes "connection string not configured". Log, report as unreachable.
            logger.LogWarning(ex, "Database connectivity check failed");
            return false;
        }
    }
}
