using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Models.Entities;

/// <summary>
/// Portal tenant. Id equals sap.Customer.Id (shared primary key), so tenant == SAP customer by construction.
/// Every customer-scoped table carries PrimaryCustomerId and is tied to it by (composite) foreign keys.
/// </summary>
public class PrimaryCustomer : AuditedEntity
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = "";
    public bool IsPortalEnabled { get; set; } = true;
    public string? Notes { get; set; }
}

public class SecondaryCustomer : AuditedEntity
{
    public int Id { get; set; }
    public int PrimaryCustomerId { get; set; }
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool CanDownloadQr { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Which sales orders a secondary customer may see (always within its own primary customer).</summary>
public class SecondaryCustomerOrderAccess
{
    public int SecondaryCustomerId { get; set; }
    public int SalesOrderId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public DateTime GrantedAtUtc { get; set; }
    public int? GrantedByUserId { get; set; }
}

/// <summary>
/// Links a SAP ship-to (ORDR.ShipToCode: the ship-to address name on the primary customer's orders, which in SAP B1 names
/// the primary customer's own customer) to one secondary customer of that primary. Every order of the primary with that
/// ship-to then belongs to the secondary, including orders created later. One ship-to belongs to at most one secondary.
/// Complements the per-order SecondaryCustomerOrderAccess mapping; it does not replace it.
/// </summary>
public class SecondaryCustomerShipTo
{
    public int PrimaryCustomerId { get; set; }
    public string ShipToCode { get; set; } = "";
    public int SecondaryCustomerId { get; set; }
    public DateTime GrantedAtUtc { get; set; }
    public int? GrantedByUserId { get; set; }
}

public class PortalRole
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

public class PortalUser : AuditedEntity
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";      // hash only, never the password
    public PortalUserType UserType { get; set; }
    public int? PrimaryCustomerId { get; set; }          // null for internal staff
    public int? SecondaryCustomerId { get; set; }        // set only for secondary-customer users
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime? LastLoginUtc { get; set; }

    // Self-registration (Primary Customer and Auditor only). Registration time is CreatedAtUtc.
    public string? Mobile { get; set; }                  // normalised (+ and digits), unique when present
    public string? CompanyName { get; set; }             // company typed by a self-registering primary customer
    public bool IsSelfRegistered { get; set; }
    public RegistrationStatus RegistrationStatus { get; set; } = RegistrationStatus.Approved; // only Approved may sign in
    public DateTime? ReviewedAtUtc { get; set; }
    public int? ReviewedByUserId { get; set; }
    public string? ReviewNote { get; set; }
}

public class PortalUserRole
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public DateTime AssignedAtUtc { get; set; }
}

public class AsBuiltLock : AuditedEntity                // one lock per sales order
{
    public int Id { get; set; }
    public int SalesOrderId { get; set; }
    public int PrimaryCustomerId { get; set; }
    public AsBuiltStatus Status { get; set; } = AsBuiltStatus.Open;
    public int? LockedByUserId { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public string? Remarks { get; set; }
}

public class AsBuiltApproval                            // append-only history of approval rounds
{
    public int Id { get; set; }
    public int AsBuiltLockId { get; set; }
    public int SubmissionNo { get; set; } = 1;           // increments on each resubmission
    public int Level { get; set; } = 1;
    public int ApproverUserId { get; set; }
    public ApprovalDecision Decision { get; set; } = ApprovalDecision.Pending;
    public DateTime? DecidedAtUtc { get; set; }
    public string? Comments { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
