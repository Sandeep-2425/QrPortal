using System.Reflection;
using QRPortal.Api.DTOs.Common;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public sealed class HealthService(IHealthRepository repository, IWebHostEnvironment env) : IHealthService
{
    private static readonly string Version =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

    public HealthStatusDto GetLiveness() =>
        Build("Healthy", new Dictionary<string, string>());

    public async Task<HealthStatusDto> GetReadinessAsync(CancellationToken cancellationToken)
    {
        var dbOk = await repository.CanConnectAsync(cancellationToken);
        var deps = new Dictionary<string, string> { ["SqlServer"] = dbOk ? "Healthy" : "Unhealthy" };
        return Build(dbOk ? "Healthy" : "Unhealthy", deps);
    }

    private HealthStatusDto Build(string status, IReadOnlyDictionary<string, string> deps) =>
        new(status, "QRPortal", Version, env.EnvironmentName, DateTime.UtcNow, deps);
}
