using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Repositories.Interfaces;

public interface IUserRepository
{
    Task<PortalUser?> FindByUserNameAsync(string userName, CancellationToken ct);
    Task<PortalUser?> FindByIdAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken ct);
    Task<IReadOnlyList<PortalUser>> ListAsync(CancellationToken ct);
    Task<ILookup<int, string>> GetRoleNamesForUsersAsync(IEnumerable<int> userIds, CancellationToken ct);

    /// <summary>Inserts the user and its roles atomically. Throws ConflictException on duplicate user name / email.</summary>
    Task AddAsync(PortalUser user, IReadOnlyCollection<string> roleNames, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>The first of login ID / email / mobile already used by another account, as a field-specific error; null when all are free.
    /// Comparison follows the database collation (case-insensitive). Pending and rejected registrations also hold their values.</summary>
    Task<Exceptions.FieldException?> FindConflictAsync(string userName, string email, string? mobile, CancellationToken ct);

    /// <summary>null = customer does not exist; otherwise whether its portal access is enabled.</summary>
    Task<bool?> GetPortalEnabledAsync(int primaryCustomerId, CancellationToken ct);
    Task<bool> SecondaryBelongsToPrimaryAsync(int secondaryCustomerId, int primaryCustomerId, CancellationToken ct);
}
