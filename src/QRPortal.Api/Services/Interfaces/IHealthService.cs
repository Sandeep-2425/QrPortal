using QRPortal.Api.DTOs.Common;

namespace QRPortal.Api.Services.Interfaces;

public interface IHealthService
{
    /// <summary>Liveness: the process is up. No external dependencies are touched.</summary>
    HealthStatusDto GetLiveness();

    /// <summary>Readiness: also verifies dependencies (SQL Server).</summary>
    Task<HealthStatusDto> GetReadinessAsync(CancellationToken cancellationToken);
}
