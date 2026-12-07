using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Services;

public interface IRegistrationService
{
    Task<RegistrationResult> RegisterPrimaryCustomerAsync(PrimaryRegistrationRequest r, CancellationToken ct);
    Task<RegistrationResult> RegisterAuditorAsync(AuditorRegistrationRequest r, CancellationToken ct);
    Task<RegistrationResult> RegisterSecondaryCustomerAsync(SecondaryRegistrationRequest r, CancellationToken ct);
    /// <summary>Public: portal-enabled primary customers whose name contains the text (at least 3 characters, at most 10 results).</summary>
    Task<IReadOnlyList<PrimaryCustomerChoice>> FindPrimaryCustomersAsync(string? q, CancellationToken ct);
    Task<IReadOnlyList<RegistrationRow>> ListAsync(RegistrationStatus? status, CancellationToken ct);
    Task<RegistrationCounts> CountsAsync(CancellationToken ct);
    Task<RegistrationRow> ApproveAsync(int userId, ApproveRegistrationRequest r, CancellationToken ct);
    Task<RegistrationRow> RejectAsync(int userId, RejectRegistrationRequest r, CancellationToken ct);
    Task<IReadOnlyList<RegistrationEvent>> HistoryAsync(int userId, CancellationToken ct);
}

/// <summary>
/// Self-registration for Primary Customers, Auditors and Secondary Customers, stored in the same app.User table as every other
/// login and hashed with the same PasswordHasher. A registration is an account in RegistrationStatus.PendingApproval: it cannot
/// sign in (AuthService refuses it) until it is approved. Nobody can register as an Administrator: each endpoint fixes the user
/// type and role itself.
///
/// Who reviews what (enforced here, whatever the caller sends):
///   Administrator    : every registration.
///   Primary customer : only Secondary Customer registrations that named that primary customer; it can approve or reject while
///                      pending. The first decision wins: once approved or rejected, the other party cannot overturn it
///                      (an administrator may still approve a rejected registration, as for every other type).
/// </summary>
public sealed class RegistrationService(
    AppDbContext db, IUserRepository users, IAuditService audit, IPasswordHasher<PortalUser> hasher,
    IOptions<AuthOptions> options, ICurrentUser current, TimeProvider time) : IRegistrationService
{
    private const string Submitted = "Your registration has been submitted. An administrator will review it, and you can sign in once it is approved.";
    private const string SubmittedSecondary = "Your registration has been submitted. Your primary customer or an administrator will review it, and you can sign in once it is approved.";

    public Task<RegistrationResult> RegisterPrimaryCustomerAsync(PrimaryRegistrationRequest r, CancellationToken ct) =>
        RegisterAsync(PortalUserType.PrimaryCustomer, RoleNames.CustomerUser, r.ContactName, r.CompanyName,
            r.Email, r.Mobile, r.UserName, r.Password, r.ConfirmPassword, null, ct);

    public Task<RegistrationResult> RegisterAuditorAsync(AuditorRegistrationRequest r, CancellationToken ct) =>
        RegisterAsync(PortalUserType.Internal, RoleNames.Auditor, r.FullName, null,
            r.Email, r.Mobile, r.UserName, r.Password, r.ConfirmPassword, null, ct);

    public async Task<RegistrationResult> RegisterSecondaryCustomerAsync(SecondaryRegistrationRequest r, CancellationToken ct)
    {
        // The primary customer must be a live tenant. Same message for "missing" and "disabled": nothing to learn by probing ids.
        if (!await db.PrimaryCustomers.AnyAsync(p => p.Id == r.PrimaryCustomerId && p.IsPortalEnabled, ct))
            throw new FieldException("primaryCustomerId", "Choose the primary customer you buy from from the list.");
        var company = r.CompanyName?.Trim() ?? "";
        if (company.Length > 0)
        {
            // Duplicate registration for the same customer under the same primary: an existing secondary customer, or a request
            // that is still waiting. (Login ID, email and mobile uniqueness are checked for every type in RegisterAsync.)
            var lower = company.ToLower();
            if (await db.SecondaryCustomers.AnyAsync(s => s.PrimaryCustomerId == r.PrimaryCustomerId && s.Name.ToLower() == lower, ct) ||
                await db.Users.AnyAsync(u => u.UserType == PortalUserType.SecondaryCustomer && u.PrimaryCustomerId == r.PrimaryCustomerId &&
                    u.RegistrationStatus == RegistrationStatus.PendingApproval && u.CompanyName != null && u.CompanyName.ToLower() == lower, ct))
                throw new FieldException("companyName", "This customer is already registered with that primary customer, or a request for it is waiting for approval.",
                    StatusCodes.Status409Conflict);
        }
        return await RegisterAsync(PortalUserType.SecondaryCustomer, RoleNames.CustomerUser, r.ContactName, r.CompanyName,
            r.Email, r.Mobile, r.UserName, r.Password, r.ConfirmPassword, r.PrimaryCustomerId, ct);
    }

    private async Task<RegistrationResult> RegisterAsync(PortalUserType type, string role, string name, string? company,
        string email, string mobile, string userName, string password, string confirm, int? primaryCustomerId, CancellationToken ct)
    {
        userName = userName.Trim();
        email = email.Trim();
        name = name.Trim();
        company = company?.Trim();
        if (name.Length == 0) throw new FieldException(type == PortalUserType.Internal ? "fullName" : "contactName", "Name is required.");
        if (company is { Length: 0 }) throw new FieldException("companyName", "Customer / company name is required.");
        var normalizedMobile = ContactRules.NormalizeMobile(mobile) ?? throw new FieldException("mobile", "Mobile number is required.");
        if (PasswordPolicy.Validate(password, userName, options.Value.MinPasswordLength) is { } weak) throw new FieldException("password", weak);
        if (!string.Equals(password, confirm, StringComparison.Ordinal)) throw new FieldException("confirmPassword", "The two passwords do not match.");
        if (await users.FindConflictAsync(userName, email, normalizedMobile, ct) is { } taken) throw taken;

        var user = new PortalUser
        {
            UserName = userName,
            Email = email,
            DisplayName = name,
            CompanyName = company,
            Mobile = normalizedMobile,
            UserType = type,                     // Internal + Auditor role = the Auditor portal; never Administrator
            // A primary customer is linked to its SAP customer when approved. A secondary customer names its primary customer
            // now (that is who reviews it); its SecondaryCustomer row is created on approval.
            PrimaryCustomerId = type == PortalUserType.SecondaryCustomer ? primaryCustomerId : null,
            SecondaryCustomerId = null,
            IsActive = true,
            IsSelfRegistered = true,
            RegistrationStatus = RegistrationStatus.PendingApproval,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        await users.AddAsync(user, [role], ct);

        await audit.LogAsync(AuditAction.Create, "User", user.Id.ToString(), null, user.UserName, user.PrimaryCustomerId,
            newValues: new { selfRegistered = true, portal = PortalOf(type), user.UserName, user.Email, user.Mobile, user.CompanyName,
                requestedPrimaryCustomerId = user.PrimaryCustomerId, status = user.RegistrationStatus.ToString() }, ct: ct);
        return new RegistrationResult(user.RegistrationStatus.ToString(), type == PortalUserType.SecondaryCustomer ? SubmittedSecondary : Submitted);
    }

    public async Task<IReadOnlyList<PrimaryCustomerChoice>> FindPrimaryCustomersAsync(string? q, CancellationToken ct)
    {
        var s = q?.Trim() ?? "";
        if (s.Length < 3) return [];                                    // no listing of every customer
        return await db.PrimaryCustomers.AsNoTracking().Where(p => p.IsPortalEnabled && p.DisplayName.Contains(s))
            .OrderBy(p => p.DisplayName).Take(10).Select(p => new PrimaryCustomerChoice(p.Id, p.DisplayName)).ToListAsync(ct);
    }

    /// <summary>The self-registrations the caller may see: all for an administrator; for a primary customer, its own secondaries'.</summary>
    private IQueryable<PortalUser> Reviewable()
    {
        var q = db.Users.Where(u => u.IsSelfRegistered);
        if (current.IsAdministrator) return q;
        if (current.IsPrimaryCustomer && current.PrimaryCustomerId is { } pc)
            return q.Where(u => u.UserType == PortalUserType.SecondaryCustomer && u.PrimaryCustomerId == pc);
        return q.Where(_ => false);
    }

    public async Task<IReadOnlyList<RegistrationRow>> ListAsync(RegistrationStatus? status, CancellationToken ct)
    {
        var q = Reviewable().AsNoTracking();
        if (status is { } s) q = q.Where(u => u.RegistrationStatus == s);
        return await Rows(q.OrderBy(u => u.RegistrationStatus == RegistrationStatus.PendingApproval ? 0 : 1).ThenByDescending(u => u.CreatedAtUtc)
            .Take(1000)).ToListAsync(ct);
    }

    public async Task<RegistrationCounts> CountsAsync(CancellationToken ct)
    {
        var c = await Reviewable().GroupBy(u => u.RegistrationStatus).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        int N(RegistrationStatus s) => c.FirstOrDefault(x => x.Key == s)?.N ?? 0;
        return new RegistrationCounts(N(RegistrationStatus.PendingApproval), N(RegistrationStatus.Approved), N(RegistrationStatus.Rejected));
    }

    public async Task<RegistrationRow> ApproveAsync(int userId, ApproveRegistrationRequest r, CancellationToken ct)
    {
        var user = await FindReviewable(userId, ct);
        // A secondary registration has two reviewers (its primary customer and the administrators): the first decision counts,
        // so a rejected one stays rejected. Primary / auditor registrations keep the administrator's option to approve after all.
        if (user.RegistrationStatus != RegistrationStatus.PendingApproval && (!current.IsAdministrator || user.UserType == PortalUserType.SecondaryCustomer))
            throw new AppException(user.UserType == PortalUserType.SecondaryCustomer
                ? "This registration was already rejected. The customer can register again if needed."
                : "This registration was already rejected. Only an administrator can still approve it.", StatusCodes.Status409Conflict);
        var now = time.GetUtcNow().UtcDateTime;
        var was = user.RegistrationStatus;

        if (user.UserType == PortalUserType.SecondaryCustomer)
            return await ApproveSecondaryAsync(user, r, was, now, ct);

        PrimaryCustomer? newTenant = null;
        if (user.UserType == PortalUserType.PrimaryCustomer)
        {
            if (r.SapCustomerId is not { } sapId) throw new FieldException("sapCustomerId", "Choose the SAP customer this registration belongs to.");
            var sap = await db.SapCustomers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == sapId, ct)
                ?? throw new FieldException("sapCustomerId", "SAP customer not found. Synchronise it from SAP first.", StatusCodes.Status404NotFound);
            var tenant = await db.PrimaryCustomers.FirstOrDefaultAsync(p => p.Id == sap.Id, ct);
            if (tenant is null)
            {
                if (!sap.IsActive) throw new FieldException("sapCustomerId", "That SAP customer is inactive.");
                newTenant = new PrimaryCustomer { Id = sap.Id, DisplayName = sap.CardName, IsPortalEnabled = true, CreatedByUserId = current.UserId };
            }
            else if (!tenant.IsPortalEnabled)
                throw new FieldException("sapCustomerId", "Portal access is disabled for that customer. Enable it under Primary Customers first.");
            user.PrimaryCustomerId = sap.Id;
        }

        user.RegistrationStatus = RegistrationStatus.Approved;
        user.IsActive = true;
        Review(user, now, r.Note);

        // New tenant and approval in one SaveChanges (one transaction): the check constraint allows an approved
        // primary-customer login only together with its tenant, so either both are written or neither.
        if (newTenant is not null) db.PrimaryCustomers.Add(newTenant);
        await db.SaveChangesAsync(ct);

        if (newTenant is not null)
            await audit.LogAsync(AuditAction.Create, "PrimaryCustomer", newTenant.Id.ToString(), current.UserId, current.UserName, newTenant.Id,
                newValues: new { newTenant.DisplayName, fromRegistration = user.UserName }, ct: ct);
        await audit.LogAsync(AuditAction.Approve, "User", user.Id.ToString(), current.UserId, current.UserName, user.PrimaryCustomerId,
            oldValues: new { status = was.ToString() },
            newValues: new { status = user.RegistrationStatus.ToString(), user.UserName, user.PrimaryCustomerId, note = user.ReviewNote }, ct: ct);
        return await Row(user.Id, ct);
    }

    /// <summary>
    /// Creates the secondary customer under the primary customer it registered with, links the login to it, and optionally links SAP
    /// ship-tos, all in one transaction: the check constraint allows an approved secondary login only together with its customer.
    /// </summary>
    private async Task<RegistrationRow> ApproveSecondaryAsync(PortalUser user, ApproveRegistrationRequest r, RegistrationStatus was, DateTime now, CancellationToken ct)
    {
        if (user.PrimaryCustomerId is not { } pid) throw new AppException("This registration does not name a primary customer.");
        var tenant = await db.PrimaryCustomers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid, ct) ?? throw new NotFoundException("Primary customer not found.");
        if (!tenant.IsPortalEnabled) throw new AppException("Portal access is disabled for the primary customer " + tenant.DisplayName + ".");
        var name = (user.CompanyName ?? user.DisplayName).Trim();
        var lower = name.ToLower();
        if (await db.SecondaryCustomers.AnyAsync(s => s.PrimaryCustomerId == pid && s.Name.ToLower() == lower, ct))
            throw new FieldException("companyName", $"A secondary customer named \"{name}\" already exists under {tenant.DisplayName}.", StatusCodes.Status409Conflict);

        SecondaryCustomer? created = null;
        List<string> shipTos = [];
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            created = new SecondaryCustomer
            {
                PrimaryCustomerId = pid, Name = name, ContactName = user.DisplayName, Email = user.Email, Phone = user.Mobile,
                CanDownloadQr = r.CanDownloadQr, IsActive = true, CreatedByUserId = current.UserId
            };
            db.SecondaryCustomers.Add(created);
            await db.SaveChangesAsync(ct);
            shipTos = await ShipToLinks.SetAsync(db, created, r.ShipToCodes, current.UserId, ct);
            user.SecondaryCustomerId = created.Id;
            user.RegistrationStatus = RegistrationStatus.Approved;
            user.IsActive = true;
            Review(user, now, r.Note);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        await audit.LogAsync(AuditAction.Create, "SecondaryCustomer", created!.Id.ToString(), current.UserId, current.UserName, pid,
            newValues: new { created.Name, fromRegistration = user.UserName, created.CanDownloadQr, shipTos }, ct: ct);
        await audit.LogAsync(AuditAction.Approve, "User", user.Id.ToString(), current.UserId, current.UserName, pid,
            oldValues: new { status = was.ToString() },
            newValues: new { status = user.RegistrationStatus.ToString(), user.UserName, secondaryCustomerId = created.Id, approverRole = RoleOfCaller(),
                note = user.ReviewNote }, ct: ct);
        return await Row(user.Id, ct);
    }

    public async Task<RegistrationRow> RejectAsync(int userId, RejectRegistrationRequest r, CancellationToken ct)
    {
        var user = await FindReviewable(userId, ct);
        if (user.RegistrationStatus != RegistrationStatus.PendingApproval)
            throw new AppException("Only a registration that is pending approval can be rejected.", StatusCodes.Status409Conflict);
        if (string.IsNullOrWhiteSpace(r.Reason)) throw new FieldException("reason", "Give a reason for the rejection.");

        user.RegistrationStatus = RegistrationStatus.Rejected;
        Review(user, time.GetUtcNow().UtcDateTime, r.Reason);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Reject, "User", user.Id.ToString(), current.UserId, current.UserName,
            user.UserType == PortalUserType.SecondaryCustomer ? user.PrimaryCustomerId : null,
            oldValues: new { status = nameof(RegistrationStatus.PendingApproval) },
            newValues: new { status = user.RegistrationStatus.ToString(), user.UserName, approverRole = RoleOfCaller(), reason = user.ReviewNote }, ct: ct);
        return await Row(user.Id, ct);
    }

    /// <summary>Submitted, approved / rejected (by whom, in which role) and refused sign-ins, oldest first, from the audit trail.</summary>
    public async Task<IReadOnlyList<RegistrationEvent>> HistoryAsync(int userId, CancellationToken ct)
    {
        var user = await Reviewable().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException("Registration not found.");
        var id = user.Id.ToString();
        var rows = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == "User" && a.EntityId == id &&
                (a.Action == AuditAction.Create || a.Action == AuditAction.Approve || a.Action == AuditAction.Reject || a.Action == AuditAction.LoginFailed))
            .OrderBy(a => a.Id).Take(200).ToListAsync(ct);
        var actorIds = rows.Where(a => a.UserId != null).Select(a => a.UserId!.Value).Distinct().ToList();
        var actors = await db.Users.AsNoTracking().Where(u => actorIds.Contains(u.Id)).Select(u => new { u.Id, u.UserType })
            .ToDictionaryAsync(u => u.Id, u => u.UserType, ct);
        return rows.Select(a => new RegistrationEvent(a.OccurredAtUtc,
            a.Action switch
            {
                AuditAction.Create => "Submitted",
                AuditAction.Approve => "Approved",
                AuditAction.Reject => "Rejected",
                _ => "Sign-in refused"
            },
            a.Action == AuditAction.Create || a.Action == AuditAction.LoginFailed ? user.UserName : a.UserName,
            a.Action is AuditAction.Approve or AuditAction.Reject && a.UserId is { } uid && actors.TryGetValue(uid, out var t)
                ? (t == PortalUserType.PrimaryCustomer ? "Primary Customer" : "Administrator") : null,
            Detail(a))).ToList();
    }

    private static string? Detail(AuditLog a)
    {
        if (string.IsNullOrEmpty(a.NewValues)) return null;
        try
        {
            using var doc = JsonDocument.Parse(a.NewValues);
            foreach (var key in new[] { "reason", "note" })
                if (doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s)
                    return key == "reason" && a.Action == AuditAction.LoginFailed ? AuditMessages.LoginFailure(s)
                         : (key == "reason" ? "Reason: " : "Note: ") + s;
        }
        catch (JsonException) { }
        return null;
    }

    /// <summary>
    /// Pending, or rejected (an administrator may change their mind and approve), within what the caller may review: a primary
    /// customer gets 404 for any registration that is not a secondary customer of its own. Approved accounts are managed under Users.
    /// </summary>
    private async Task<PortalUser> FindReviewable(int userId, CancellationToken ct)
    {
        var user = await Reviewable().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("Registration not found.");
        if (user.RegistrationStatus == RegistrationStatus.Approved)
            throw new AppException("This registration is already approved. Manage the account under Users.", StatusCodes.Status409Conflict);
        return user;
    }

    private void Review(PortalUser user, DateTime now, string? note)
    {
        user.ReviewedAtUtc = now;
        user.ReviewedByUserId = current.UserId;
        user.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        user.UpdatedAtUtc = now;
        user.UpdatedByUserId = current.UserId;
    }

    private string RoleOfCaller() => current.IsAdministrator ? "Administrator" : "Primary Customer";

    private static string PortalOf(PortalUserType type) => type switch
    {
        PortalUserType.Internal => PortalNames.Auditor,
        PortalUserType.SecondaryCustomer => PortalNames.SecondaryCustomer,
        _ => PortalNames.PrimaryCustomer
    };

    private async Task<RegistrationRow> Row(int id, CancellationToken ct) =>
        await Rows(db.Users.AsNoTracking().Where(u => u.Id == id)).FirstAsync(ct);

    private IQueryable<RegistrationRow> Rows(IQueryable<PortalUser> q) => q.Select(u => new RegistrationRow(
        u.Id,
        u.UserType == PortalUserType.PrimaryCustomer ? PortalNames.PrimaryCustomer
            : u.UserType == PortalUserType.SecondaryCustomer ? PortalNames.SecondaryCustomer : PortalNames.Auditor,
        u.UserName, u.DisplayName, u.CompanyName, u.Email, u.Mobile, u.RegistrationStatus.ToString(),
        u.CreatedAtUtc, u.ReviewedAtUtc,
        db.Users.Where(a => a.Id == u.ReviewedByUserId).Select(a => a.UserName).FirstOrDefault(),
        u.ReviewNote, u.PrimaryCustomerId,
        db.PrimaryCustomers.Where(p => p.Id == u.PrimaryCustomerId).Select(p => p.DisplayName).FirstOrDefault(),
        db.Users.Where(a => a.Id == u.ReviewedByUserId)
            .Select(a => a.UserType == PortalUserType.PrimaryCustomer ? "Primary Customer" : "Administrator").FirstOrDefault(),
        u.SecondaryCustomerId));
}
