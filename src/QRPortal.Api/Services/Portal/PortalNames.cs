using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services;

/// <summary>The four authenticated experiences from the FRD (section 1). Derived from the user type and roles.</summary>
public static class PortalNames
{
    public const string Administrator = "Administrator";
    public const string PrimaryCustomer = "PrimaryCustomer";
    public const string SecondaryCustomer = "SecondaryCustomer";
    public const string Auditor = "Auditor";

    public static string For(PortalUserType type, IEnumerable<string> roles) => type switch
    {
        PortalUserType.PrimaryCustomer => PrimaryCustomer,
        PortalUserType.SecondaryCustomer => SecondaryCustomer,
        _ => roles.Contains(RoleNames.Administrator) ? Administrator
           : roles.Contains(RoleNames.Auditor) ? Auditor
           : Administrator,   // other internal staff use the staff console; admin-only endpoints still refuse them
    };
}

/// <summary>Authorization policy names (registered in AuthExtensions).</summary>
public static class Policies
{
    public const string PortalData = "PortalData";             // any of the four portals (not other internal staff)
    public const string AdminOnly = "AdminOnly";               // Administrator
    public const string ReadAll = "ReadAll";                   // Administrator or Auditor: every customer's records
    public const string PrimaryOnly = "PrimaryOnly";           // primary customer users
    public const string AdminOrPrimary = "AdminOrPrimary";     // management of customers / secondary accounts
    public const string QrSalesOrderLess = "QrSalesOrderLess"; // roles listed in Qr:SalesOrderLessRoles (default Administrator)
}

