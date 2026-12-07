using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public static class RoleNames
{
    public const string Administrator = "Administrator";
    public const string InternalUser = "InternalUser";
    public const string Approver = "Approver";
    public const string CustomerUser = "CustomerUser";
    public const string Auditor = "Auditor";

    public static readonly string[] InternalRoles = [Administrator, InternalUser, Approver, Auditor];
}

/// <summary>Builds and reads the claims stored in the session cookie.</summary>
public static class ClaimsFactory
{
    public const string UserTypeClaim = "qrp:user_type";
    public const string PrimaryCustomerClaim = "qrp:primary_customer_id";
    public const string SecondaryCustomerClaim = "qrp:secondary_customer_id";

    public static ClaimsPrincipal Create(AuthenticatedUser a)
    {
        var u = a.User;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, u.UserName),
            new(UserTypeClaim, u.UserType.ToString()),
        };
        if (u.PrimaryCustomerId is { } p) claims.Add(new Claim(PrimaryCustomerClaim, p.ToString(CultureInfo.InvariantCulture)));
        if (u.SecondaryCustomerId is { } s) claims.Add(new Claim(SecondaryCustomerClaim, s.ToString(CultureInfo.InvariantCulture)));
        claims.AddRange(a.Roles.Select(r => new Claim(ClaimTypes.Role, r)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme,
            ClaimTypes.Name, ClaimTypes.Role));
    }

    public static int? ReadInt(ClaimsPrincipal? principal, string type) =>
        int.TryParse(principal?.FindFirstValue(type), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
}

