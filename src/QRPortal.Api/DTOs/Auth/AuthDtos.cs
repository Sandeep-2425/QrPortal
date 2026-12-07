using System.ComponentModel.DataAnnotations;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.DTOs.Auth;

public sealed record LoginRequest(
    [Required, StringLength(100)] string UserName,
    [Required, StringLength(128)] string Password,
    // Which login panel was used. Optional for API clients; the sign-in page always sends it.
    [RegularExpression("^(Administrator|PrimaryCustomer|SecondaryCustomer|Auditor)$")] string? Portal = null);

public sealed record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128)] string NewPassword);

public sealed record CreateUserRequest(
    [Required, StringLength(100, MinimumLength = 3)] string UserName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(200)] string DisplayName,
    [Required, StringLength(128)] string Password,
    PortalUserType UserType,
    int? PrimaryCustomerId,
    int? SecondaryCustomerId,
    string[]? Roles,
    [StringLength(30)] string? Mobile = null);     // optional for administrator-created accounts; unique when given

public sealed record SetActiveRequest(bool IsActive);

public sealed record UserDto(
    int Id, string UserName, string Email, string DisplayName, string UserType,
    int? PrimaryCustomerId, int? SecondaryCustomerId, bool IsActive,
    IReadOnlyList<string> Roles, DateTime? LastLoginUtc, string Portal,
    string RegistrationStatus, bool IsSelfRegistered, string? Mobile)
{
    public static UserDto From(PortalUser u, IEnumerable<string> roles) =>
        new(u.Id, u.UserName, u.Email, u.DisplayName, u.UserType.ToString(), u.PrimaryCustomerId,
            u.SecondaryCustomerId, u.IsActive, roles.OrderBy(r => r).ToList(), u.LastLoginUtc,
            Services.PortalNames.For(u.UserType, roles), u.RegistrationStatus.ToString(), u.IsSelfRegistered, u.Mobile);
}

