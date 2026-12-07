namespace QRPortal.Api.Repositories.Interfaces;

/// <summary>Data-access contract for connectivity checks against the QRPortal database.</summary>
public interface IHealthRepository
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
