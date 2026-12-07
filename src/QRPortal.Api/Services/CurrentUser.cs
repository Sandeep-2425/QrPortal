using System.Security.Claims;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
    public int? UserId => ClaimsFactory.ReadInt(Principal, ClaimTypes.NameIdentifier);
    public string? UserName => Principal?.FindFirstValue(ClaimTypes.Name);
    public PortalUserType? UserType =>
        Enum.TryParse<PortalUserType>(Principal?.FindFirstValue(ClaimsFactory.UserTypeClaim), out var t) ? t : null;
    public int? PrimaryCustomerId => ClaimsFactory.ReadInt(Principal, ClaimsFactory.PrimaryCustomerClaim);
    public int? SecondaryCustomerId => ClaimsFactory.ReadInt(Principal, ClaimsFactory.SecondaryCustomerClaim);
    public bool IsInternal => UserType == PortalUserType.Internal;
    public bool IsAdministrator => Principal?.IsInRole(RoleNames.Administrator) == true;
    public bool IsAuditor => IsInternal && Principal?.IsInRole(RoleNames.Auditor) == true;
    public bool IsPrimaryCustomer => UserType == PortalUserType.PrimaryCustomer;
    public bool IsSecondaryCustomer => UserType == PortalUserType.SecondaryCustomer;
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? CorrelationId => accessor.HttpContext?.TraceIdentifier;

    public void EnsureCanAccessCustomer(int primaryCustomerId)
    {
        if (!IsAuthenticated) throw new UnauthorizedException("Authentication required.");
        if (IsInternal) return;
        if (PrimaryCustomerId != primaryCustomerId) throw new ForbiddenException();
    }
}

