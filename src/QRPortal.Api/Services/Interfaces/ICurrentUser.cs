using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services.Interfaces;

/// <summary>The authenticated caller, read from the session cookie's claims. Basis for tenant isolation.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    int? UserId { get; }
    string? UserName { get; }
    PortalUserType? UserType { get; }
    int? PrimaryCustomerId { get; }
    int? SecondaryCustomerId { get; }
    bool IsInternal { get; }
    bool IsAdministrator { get; }
    bool IsAuditor { get; }
    bool IsPrimaryCustomer { get; }
    bool IsSecondaryCustomer { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }

    /// <summary>Internal staff may access any customer; customer users only their own tenant. Throws 403 otherwise.</summary>
    void EnsureCanAccessCustomer(int primaryCustomerId);
}

