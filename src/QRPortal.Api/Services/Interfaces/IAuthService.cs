using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Services.Interfaces;

public sealed record AuthenticatedUser(PortalUser User, IReadOnlyList<string> Roles);

public interface IAuthService
{
    /// <summary>Verifies credentials. Any failure throws a generic 401 (no hint whether the user exists or is locked).</summary>
    Task<AuthenticatedUser> LoginAsync(string userName, string password, CancellationToken ct);

    /// <summary>As above, but the account must also belong to <paramref name="portal"/> (null = any portal).</summary>
    Task<AuthenticatedUser> LoginAsync(string userName, string password, string? portal, CancellationToken ct);

    Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct);
}
