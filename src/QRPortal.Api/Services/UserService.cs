using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public sealed class UserService(
    IUserRepository users, IAuditService audit, IPasswordHasher<PortalUser> hasher, IOptions<AuthOptions> options) : IUserService
{
    public async Task<UserDto> CreateAsync(CreateUserRequest r, int? actorUserId, string? actorUserName, CancellationToken ct)
    {
        var userName = r.UserName.Trim();
        var problem = PasswordPolicy.Validate(r.Password, userName, options.Value.MinPasswordLength);
        if (problem is not null) throw new AppException(problem);

        string[] roles;
        switch (r.UserType)
        {
            case PortalUserType.Internal:
                if (r.PrimaryCustomerId is not null || r.SecondaryCustomerId is not null)
                    throw new AppException("Internal users cannot belong to a customer.");
                roles = (r.Roles ?? []).Distinct().ToArray();
                if (roles.Length == 0) throw new AppException("At least one role is required for an internal user.");
                if (roles.Any(x => !RoleNames.InternalRoles.Contains(x)))
                    throw new AppException($"Internal roles must be among: {string.Join(", ", RoleNames.InternalRoles)}.");
                if (roles.Contains(RoleNames.Auditor) && roles.Length > 1)
                    throw new AppException("The Auditor role is read-only and cannot be combined with other roles.");
                break;

            case PortalUserType.PrimaryCustomer:
                if (r.SecondaryCustomerId is not null) throw new AppException("A primary customer user cannot have a secondary customer.");
                await RequirePortalCustomerAsync(r.PrimaryCustomerId, ct);
                roles = [RoleNames.CustomerUser];
                break;

            case PortalUserType.SecondaryCustomer:
                var primary = await RequirePortalCustomerAsync(r.PrimaryCustomerId, ct);
                if (r.SecondaryCustomerId is not { } sec || !await users.SecondaryBelongsToPrimaryAsync(sec, primary, ct))
                    throw new AppException("Secondary customer does not exist under that primary customer.");
                roles = [RoleNames.CustomerUser];
                break;

            default:
                throw new AppException("Unknown user type.");
        }

        var email = (r.Email ?? "").Trim();
        var mobile = ContactRules.NormalizeMobile(r.Mobile);
        if (await users.FindConflictAsync(userName, email, mobile, ct) is { } taken) throw taken;

        // Created by an administrator (or the bootstrap command): approved and active at once, never "pending".
        var user = new PortalUser
        {
            UserName = userName,
            Email = email,
            DisplayName = r.DisplayName.Trim(),
            Mobile = mobile,
            UserType = r.UserType,
            PrimaryCustomerId = r.UserType == PortalUserType.Internal ? null : r.PrimaryCustomerId,
            SecondaryCustomerId = r.UserType == PortalUserType.SecondaryCustomer ? r.SecondaryCustomerId : null,
            IsActive = true,
            RegistrationStatus = RegistrationStatus.Approved,
            CreatedByUserId = actorUserId,
        };
        user.PasswordHash = hasher.HashPassword(user, r.Password);

        await users.AddAsync(user, roles, ct);
        await audit.LogAsync(AuditAction.Create, "User", user.Id.ToString(), actorUserId, actorUserName, user.PrimaryCustomerId,
            newValues: new { user.UserName, user.Email, user.Mobile, UserType = user.UserType.ToString(), user.PrimaryCustomerId, user.SecondaryCustomerId, roles,
                createdBy = actorUserId is null ? "bootstrap" : "administrator" }, ct: ct);
        return UserDto.From(user, roles);
    }

    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct)
    {
        var list = await users.ListAsync(ct);
        var roles = await users.GetRoleNamesForUsersAsync(list.Select(u => u.Id), ct);
        return list.Select(u => UserDto.From(u, roles[u.Id])).ToList();
    }

    public async Task<UserDto> SetActiveAsync(int userId, bool isActive, int actorUserId, string? actorUserName, CancellationToken ct)
    {
        if (userId == actorUserId && !isActive) throw new AppException("You cannot deactivate your own account.");
        var user = await users.FindByIdAsync(userId, ct) ?? throw new NotFoundException("User not found.");
        var was = user.IsActive;
        user.IsActive = isActive;
        user.UpdatedAtUtc = DateTime.UtcNow;
        user.UpdatedByUserId = actorUserId;
        await users.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "User", user.Id.ToString(), actorUserId, actorUserName, user.PrimaryCustomerId,
            oldValues: new { IsActive = was }, newValues: new { IsActive = isActive }, ct: ct);
        return UserDto.From(user, await users.GetRoleNamesAsync(user.Id, ct));
    }

    private async Task<int> RequirePortalCustomerAsync(int? primaryCustomerId, CancellationToken ct)
    {
        if (primaryCustomerId is not { } id) throw new AppException("PrimaryCustomerId is required for customer users.");
        var enabled = await users.GetPortalEnabledAsync(id, ct);
        if (enabled is null) throw new AppException("Primary customer does not exist.");
        if (enabled == false) throw new AppException("Portal access is disabled for that customer.");
        return id;
    }
}

