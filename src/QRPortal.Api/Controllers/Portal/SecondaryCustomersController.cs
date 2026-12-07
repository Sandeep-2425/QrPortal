using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// Secondary customer management (FRD section 6). Administrator and primary customers only. A primary customer is pinned to
/// their own tenant by the caller's claim, never by a request value; a secondary id from another tenant is a 404.
/// Auditors and secondary customers are refused by the policy before any code here runs.
/// </summary>
[ApiController]
[Route("api/secondary-customers")]
[Authorize(Policy = Policies.AdminOrPrimary)]
public sealed class SecondaryCustomersController(AppDbContext db, IUserService users, IAuditService audit, ICurrentUser current,
    IPasswordHasher<PortalUser> hasher, IOptions<AuthOptions> auth) : ControllerBase
{
    private IQueryable<SecondaryCustomer> Tenant() =>
        current.IsAdministrator ? db.SecondaryCustomers : db.SecondaryCustomers.Where(s => s.PrimaryCustomerId == current.PrimaryCustomerId);

    private async Task<SecondaryCustomer> Find(int id, CancellationToken ct) =>
        await Tenant().FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Secondary customer not found.");

    [HttpGet]
    public async Task<IReadOnlyList<SecondaryRow>> List(CancellationToken ct) =>
        await Tenant().AsNoTracking().OrderBy(s => s.PrimaryCustomerId).ThenBy(s => s.Name).Select(s => new SecondaryRow(
            s.Id, s.PrimaryCustomerId, db.PrimaryCustomers.Where(p => p.Id == s.PrimaryCustomerId).Select(p => p.DisplayName).FirstOrDefault() ?? "",
            s.Name, s.ContactName, s.Email, s.Phone, s.IsActive, s.CanDownloadQr,
            db.SecondaryCustomerOrderAccesses.Count(a => a.SecondaryCustomerId == s.Id),
            db.Users.Where(u => u.SecondaryCustomerId == s.Id).Select(u => u.UserName).FirstOrDefault(),
            db.Users.Where(u => u.SecondaryCustomerId == s.Id).Select(u => u.LastLoginUtc).FirstOrDefault(),
            db.SecondaryCustomerShipTos.Count(t => t.SecondaryCustomerId == s.Id))).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<SecondaryRow>> Create(SecondaryCreateRequest r, CancellationToken ct)
    {
        var primaryId = current.IsAdministrator ? r.PrimaryCustomerId : current.PrimaryCustomerId;
        if (primaryId is not { } pid) throw new AppException("PrimaryCustomerId is required.");
        if (string.IsNullOrWhiteSpace(r.Name)) throw new AppException("Customer name is required.");
        if (PasswordPolicy.Validate(r.Password, r.UserName?.Trim() ?? "", auth.Value.MinPasswordLength) is { } problem) throw new AppException(problem);
        if (await db.SecondaryCustomers.AnyAsync(s => s.PrimaryCustomerId == pid && s.Name == r.Name.Trim(), ct))
            throw new ConflictException("A secondary customer with this name already exists.");

        var s = new SecondaryCustomer { PrimaryCustomerId = pid, Name = r.Name.Trim(), ContactName = r.ContactName?.Trim(), Email = r.Email?.Trim(),
            Phone = r.Phone?.Trim(), CanDownloadQr = r.CanDownloadQr, IsActive = true, CreatedByUserId = current.UserId };
        db.SecondaryCustomers.Add(s);
        await db.SaveChangesAsync(ct);
        try
        {
            await users.CreateAsync(new CreateUserRequest(r.UserName ?? "", s.Email ?? "", s.ContactName ?? s.Name, r.Password,
                PortalUserType.SecondaryCustomer, pid, s.Id, null), current.UserId, current.UserName, ct);
        }
        catch
        {
            db.SecondaryCustomers.Remove(s);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        await audit.LogAsync(AuditAction.Create, "SecondaryCustomer", s.Id.ToString(), current.UserId, current.UserName, pid, newValues: new { s.Name, s.CanDownloadQr }, ct: ct);
        return Created($"/api/secondary-customers/{s.Id}", (await List(ct)).First(x => x.Id == s.Id));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SecondaryUpdateRequest r, CancellationToken ct)
    {
        var s = await Find(id, ct);
        if (string.IsNullOrWhiteSpace(r.Name)) throw new AppException("Customer name is required.");
        var old = new { s.Name, s.ContactName, s.Email, s.Phone, s.CanDownloadQr };
        s.Name = r.Name.Trim(); s.ContactName = r.ContactName?.Trim(); s.Email = r.Email?.Trim(); s.Phone = r.Phone?.Trim();
        s.CanDownloadQr = r.CanDownloadQr; s.UpdatedAtUtc = DateTime.UtcNow; s.UpdatedByUserId = current.UserId;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("A secondary customer with this name already exists."); }
        await audit.LogAsync(AuditAction.Update, "SecondaryCustomer", id.ToString(), current.UserId, current.UserName, s.PrimaryCustomerId, old,
            new { s.Name, s.ContactName, s.Email, s.Phone, s.CanDownloadQr }, ct);
        return NoContent();
    }

    /// <summary>Activates or deactivates the customer and their logins (takes effect at once). QR codes are never touched.</summary>
    [HttpPut("{id:int}/active")]
    public async Task<IActionResult> SetActive(int id, SetActiveRequest r, CancellationToken ct)
    {
        var s = await Find(id, ct);
        s.IsActive = r.IsActive; s.UpdatedAtUtc = DateTime.UtcNow; s.UpdatedByUserId = current.UserId;
        foreach (var u in await db.Users.Where(u => u.SecondaryCustomerId == id).ToListAsync(ct)) u.IsActive = r.IsActive;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "SecondaryCustomer", id.ToString(), current.UserId, current.UserName, s.PrimaryCustomerId, newValues: new { r.IsActive }, ct: ct);
        return NoContent();
    }

    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest r, CancellationToken ct)
    {
        var s = await Find(id, ct);
        var login = await db.Users.FirstOrDefaultAsync(u => u.SecondaryCustomerId == id, ct) ?? throw new NotFoundException("This customer has no login.");
        if (PasswordPolicy.Validate(r.NewPassword, login.UserName, auth.Value.MinPasswordLength) is { } problem) throw new AppException(problem);
        login.PasswordHash = hasher.HashPassword(login, r.NewPassword);
        login.FailedLoginCount = 0; login.LockoutEndUtc = null;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "SecondaryCustomer", id.ToString(), current.UserId, current.UserName, s.PrimaryCustomerId, newValues: new { field = "password reset" }, ct: ct);
        return NoContent();
    }

    /// <summary>Orders this customer may see, listed from the tenant's own orders with the current mapping marked.</summary>
    [HttpGet("{id:int}/orders")]
    public async Task<IReadOnlyList<MappableOrder>> Mapping(int id, CancellationToken ct)
    {
        var s = await Find(id, ct);
        return await db.SapSalesOrders.AsNoTracking().Where(o => o.CustomerId == s.PrimaryCustomerId && !o.IsCancelled)
            .OrderByDescending(o => o.DocDate).Take(500)
            .Select(o => new MappableOrder(o.Id, o.DocNum, o.Project, db.SecondaryCustomerOrderAccesses.Any(a => a.SecondaryCustomerId == id && a.SalesOrderId == o.Id))).ToListAsync(ct);
    }

    [HttpPut("{id:int}/orders")]
    public async Task<IActionResult> SetMapping(int id, OrderMappingDto r, CancellationToken ct)
    {
        var s = await Find(id, ct);
        var wanted = (r.SalesOrderIds ?? []).Distinct().ToList();
        var valid = await db.SapSalesOrders.Where(o => o.CustomerId == s.PrimaryCustomerId && wanted.Contains(o.Id)).Select(o => o.Id).ToListAsync(ct);
        if (valid.Count != wanted.Count) throw new AppException("One or more orders do not belong to this customer's tenant.");

        var existing = await db.SecondaryCustomerOrderAccesses.Where(a => a.SecondaryCustomerId == id).ToListAsync(ct);
        db.SecondaryCustomerOrderAccesses.RemoveRange(existing.Where(a => !wanted.Contains(a.SalesOrderId)));
        db.SecondaryCustomerOrderAccesses.AddRange(wanted.Where(w => existing.All(a => a.SalesOrderId != w)).Select(w => new SecondaryCustomerOrderAccess
        { SecondaryCustomerId = id, SalesOrderId = w, PrimaryCustomerId = s.PrimaryCustomerId, GrantedAtUtc = DateTime.UtcNow, GrantedByUserId = current.UserId }));
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "SecondaryCustomerOrderAccess", id.ToString(), current.UserId, current.UserName, s.PrimaryCustomerId, newValues: new { orders = wanted }, ct: ct);
        return NoContent();
    }

    // ---------- SAP ship-to links: every order of the primary with a linked ship-to belongs to that secondary customer ----------

    /// <summary>
    /// The SAP ship-tos found on a primary customer's orders, with order counts and the secondary customer each is linked to.
    /// A primary customer always gets its own; an administrator names the primary customer.
    /// </summary>
    [HttpGet("ship-tos")]
    public async Task<IReadOnlyList<ShipToOption>> ShipTos(int? primaryCustomerId, CancellationToken ct)
    {
        var pid = current.IsAdministrator ? primaryCustomerId : current.PrimaryCustomerId;
        if (pid is not { } p) throw new AppException("primaryCustomerId is required.");
        return await ShipToLinks.OptionsAsync(db, p, ct);
    }

    [HttpGet("{id:int}/ship-tos")]
    public async Task<IReadOnlyList<string>> LinkedShipTos(int id, CancellationToken ct)
    {
        var s = await Find(id, ct);
        return await db.SecondaryCustomerShipTos.AsNoTracking().Where(t => t.SecondaryCustomerId == s.Id).OrderBy(t => t.ShipToCode)
            .Select(t => t.ShipToCode).ToListAsync(ct);
    }

    /// <summary>Replaces this secondary customer's ship-to links. A ship-to already linked to another secondary customer is refused (409).</summary>
    [HttpPut("{id:int}/ship-tos")]
    public async Task<IActionResult> SetShipTos(int id, ShipToMappingDto r, CancellationToken ct)
    {
        var s = await Find(id, ct);
        var changed = await ShipToLinks.SetAsync(db, s, r.ShipToCodes, current.UserId, ct);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "SecondaryCustomerShipTo", id.ToString(), current.UserId, current.UserName, s.PrimaryCustomerId,
            newValues: new { shipTos = changed }, ct: ct);
        return NoContent();
    }
}
