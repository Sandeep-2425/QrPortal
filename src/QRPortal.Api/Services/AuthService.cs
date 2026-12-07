using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services;

public sealed class AuthService(
    IUserRepository users,
    IAuditService audit,
    IPasswordHasher<PortalUser> hasher,
    IOptions<AuthOptions> options,
    TimeProvider time,
    ILogger<AuthService> logger) : IAuthService
{
    private readonly AuthOptions _opt = options.Value;

    // Verified against when the user does not exist, so response time doesn't reveal valid user names.
    private string? _dummyHash;

    public Task<AuthenticatedUser> LoginAsync(string userName, string password, CancellationToken ct) =>
        LoginAsync(userName, password, null, ct);

    /// <summary>
    /// With <paramref name="portal"/> set, the account must belong to that portal (one of <see cref="PortalNames"/>).
    /// A mismatch fails exactly like a wrong password (same generic 401), so the sign-in page reveals nothing about the account.
    /// </summary>
    public async Task<AuthenticatedUser> LoginAsync(string userName, string password, string? portal, CancellationToken ct)
    {
        userName = (userName ?? "").Trim();
        var now = time.GetUtcNow().UtcDateTime;
        var user = await users.FindByUserNameAsync(userName, ct);

        if (user is null)
        {
            hasher.VerifyHashedPassword(new PortalUser(), _dummyHash ??= hasher.HashPassword(new PortalUser(), Guid.NewGuid().ToString("N")), password ?? "");
            await FailAsync(null, userName, "unknown user", ct);
        }

        if (!user!.IsActive) { await FailAsync(user, userName, "inactive user", ct); }
        if (user.LockoutEndUtc is { } until && until > now) { await FailAsync(user, userName, "locked out", ct); }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "");
        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            var locked = user.FailedLoginCount >= _opt.LockoutThreshold;
            if (locked)
            {
                user.LockoutEndUtc = now.AddMinutes(_opt.LockoutMinutes);
                user.FailedLoginCount = 0;
            }
            await users.SaveChangesAsync(ct);
            await FailAsync(user, userName, locked ? "bad password; account locked" : "bad password", ct);
        }

        // Only approved accounts sign in. Checked after the password, so the clearer message below is shown only to
        // someone who holds the password; everyone else still gets the generic failure.
        if (user.RegistrationStatus != RegistrationStatus.Approved)
        {
            var pending = user.RegistrationStatus == RegistrationStatus.PendingApproval;
            logger.LogWarning("Login refused for {UserName}: registration {Status}", userName, user.RegistrationStatus);
            await audit.LogAsync(AuditAction.LoginFailed, "User", user.Id.ToString(), user.Id, userName, user.PrimaryCustomerId,
                newValues: new { reason = "registration " + user.RegistrationStatus }, ct: ct);
            throw new ForbiddenException(pending
                ? (user.UserType == PortalUserType.SecondaryCustomer
                    ? "Your registration is pending approval. You can sign in once your primary customer or an administrator approves it."
                    : "Your registration is pending approval. You can sign in once an administrator approves it.")
                : "Your registration was not approved. Please contact the administrator.");
        }

        if (user.PrimaryCustomerId is { } pc && await users.GetPortalEnabledAsync(pc, ct) != true)
            await FailAsync(user, userName, "customer portal access disabled", ct);

        var roles = await users.GetRoleNamesAsync(user.Id, ct);
        if (portal is not null && PortalNames.For(user.UserType, roles) != portal)
            await FailAsync(user, userName, $"signed in through the {portal} portal, which is not this account's portal", ct);

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, password!);
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginUtc = now;
        await users.SaveChangesAsync(ct);

        await audit.LogAsync(AuditAction.Login, "User", user.Id.ToString(), user.Id, user.UserName, user.PrimaryCustomerId, ct: ct);
        return new AuthenticatedUser(user, roles);
    }

    public async Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId, ct) ?? throw new UnauthorizedException("Authentication required.");
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword ?? "") == PasswordVerificationResult.Failed)
            throw new AppException("Current password is incorrect.");

        var problem = PasswordPolicy.Validate(newPassword, user.UserName, _opt.MinPasswordLength);
        if (problem is not null) throw new AppException(problem);

        user.PasswordHash = hasher.HashPassword(user, newPassword);
        await users.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "User", user.Id.ToString(), user.Id, user.UserName, user.PrimaryCustomerId,
            newValues: new { field = "password" }, ct: ct); // never log the password itself
    }

    private async Task FailAsync(PortalUser? user, string userName, string reason, CancellationToken ct)
    {
        logger.LogWarning("Login failed for {UserName}: {Reason}", userName, reason);
        await audit.LogAsync(AuditAction.LoginFailed, "User", user?.Id.ToString(), user?.Id, userName,
            user?.PrimaryCustomerId, newValues: new { reason }, ct: ct);
        throw new UnauthorizedException("Invalid user name or password.");
    }
}
