using System.ComponentModel.DataAnnotations;
using QRPortal.Api.Services;

namespace QRPortal.Api.DTOs.Auth;

// Public self-registration. There is deliberately no user-type or role field: the endpoint decides what is created,
// so nobody can register as an Administrator. A secondary customer registers under a primary customer it names.

public sealed record PrimaryRegistrationRequest(
    [Required(ErrorMessage = "Customer / company name is required."), StringLength(200)] string CompanyName,
    [Required(ErrorMessage = "Contact person name is required."), StringLength(200)] string ContactName,
    [Required(ErrorMessage = "Email address is required."), StringLength(256),
     RegularExpression(ContactRules.EmailPattern, ErrorMessage = "Enter a valid email address.")] string Email,
    [Required(ErrorMessage = "Mobile number is required."), StringLength(30)] string Mobile,
    [Required(ErrorMessage = "Login ID is required."), RegularExpression(ContactRules.LoginIdPattern, ErrorMessage = ContactRules.LoginIdMessage)] string UserName,
    [Required(ErrorMessage = "Password is required."), StringLength(128)] string Password,
    [Required(ErrorMessage = "Please confirm the password."), StringLength(128)] string ConfirmPassword);

public sealed record AuditorRegistrationRequest(
    [Required(ErrorMessage = "Full name is required."), StringLength(200)] string FullName,
    [Required(ErrorMessage = "Email address is required."), StringLength(256),
     RegularExpression(ContactRules.EmailPattern, ErrorMessage = "Enter a valid email address.")] string Email,
    [Required(ErrorMessage = "Mobile number is required."), StringLength(30)] string Mobile,
    [Required(ErrorMessage = "Login ID is required."), RegularExpression(ContactRules.LoginIdPattern, ErrorMessage = ContactRules.LoginIdMessage)] string UserName,
    [Required(ErrorMessage = "Password is required."), StringLength(128)] string Password,
    [Required(ErrorMessage = "Please confirm the password."), StringLength(128)] string ConfirmPassword);

public sealed record SecondaryRegistrationRequest(
    [Required(ErrorMessage = "Choose the primary customer you buy from."), Range(1, int.MaxValue, ErrorMessage = "Choose the primary customer you buy from.")] int PrimaryCustomerId,
    [Required(ErrorMessage = "Customer / company name is required."), StringLength(200)] string CompanyName,
    [Required(ErrorMessage = "Contact person name is required."), StringLength(200)] string ContactName,
    [Required(ErrorMessage = "Email address is required."), StringLength(256),
     RegularExpression(ContactRules.EmailPattern, ErrorMessage = "Enter a valid email address.")] string Email,
    [Required(ErrorMessage = "Mobile number is required."), StringLength(30)] string Mobile,
    [Required(ErrorMessage = "Login ID is required."), RegularExpression(ContactRules.LoginIdPattern, ErrorMessage = ContactRules.LoginIdMessage)] string UserName,
    [Required(ErrorMessage = "Password is required."), StringLength(128)] string Password,
    [Required(ErrorMessage = "Please confirm the password."), StringLength(128)] string ConfirmPassword);

/// <summary>Public look-up of primary customers for the secondary registration form: names only, never codes or data.</summary>
public sealed record PrimaryCustomerChoice(int Id, string Name);

/// <summary>One step in a registration's history (submitted, approved, rejected, sign-in refused), from the audit trail.</summary>
public sealed record RegistrationEvent(DateTime AtUtc, string Action, string? By, string? ByRole, string? Detail);

/// <summary>What the registrant sees after submitting (no account details are echoed back).</summary>
public sealed record RegistrationResult(string Status, string Message);

/// <summary>Approving a primary customer links it to a SAP customer: an existing portal customer (the login joins it)
/// or a synchronised SAP customer that becomes a new portal customer. Not used for auditors.
/// Approving a secondary customer creates it under the primary customer it registered with; ShipToCodes optionally links
/// SAP ship-tos (the primary's orders shipped to this customer) and CanDownloadQr sets its QR download permission.</summary>
public sealed record ApproveRegistrationRequest(int? SapCustomerId, [StringLength(500)] string? Note,
    List<string>? ShipToCodes = null, bool CanDownloadQr = false);

public sealed record RejectRegistrationRequest([Required(ErrorMessage = "Give a reason for the rejection."), StringLength(500)] string Reason);

public sealed record RegistrationRow(
    int Id, string Type, string UserName, string Name, string? CompanyName, string Email, string? Mobile, string Status,
    DateTime RegisteredAtUtc, DateTime? ReviewedAtUtc, string? ReviewedBy, string? ReviewNote, int? PrimaryCustomerId, string? PrimaryCustomerName,
    string? ReviewedByRole = null, int? SecondaryCustomerId = null);

public sealed record RegistrationCounts(int Pending, int Approved, int Rejected);
