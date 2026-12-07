using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>Primary customer accounts. Administrator only; a primary customer is the SAP customer promoted to a portal tenant.</summary>
[ApiController]
[Route("api/customers")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class CustomersController(AppDbContext db, IUserService users, IAuditService audit, ICurrentUser current,
    Microsoft.Extensions.Options.IOptions<QRPortal.Api.Configuration.AuthOptions> auth) : ControllerBase
{
    public sealed record CreatePrimaryRequest(int SapCustomerId, string UserName, string Email, string DisplayName, string Password, string? Mobile = null);
    public sealed record PortalEnabledRequest(bool Enabled);

    [HttpGet]
    public async Task<IReadOnlyList<CustomerRow>> List(CancellationToken ct) =>
        await db.PrimaryCustomers.AsNoTracking().OrderBy(p => p.DisplayName).Select(p => new CustomerRow(p.Id, p.DisplayName, p.IsPortalEnabled,
            db.SecondaryCustomers.Count(s => s.PrimaryCustomerId == p.Id), db.SapSalesOrders.Count(o => o.CustomerId == p.Id),
            db.QrPanels.Count(q => q.PrimaryCustomerId == p.Id && q.Status != PanelStatus.Voided))).ToListAsync(ct);

    /// <summary>SAP customers that are synchronised but not yet portal customers.</summary>
    [HttpGet("available")]
    public async Task<object> Available(CancellationToken ct) =>
        await db.SapCustomers.AsNoTracking().Where(c => c.IsActive && !db.PrimaryCustomers.Any(p => p.Id == c.Id))
            .OrderBy(c => c.CardName).Take(500).Select(c => new { c.Id, c.CardCode, c.CardName }).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<CustomerRow>> Create(CreatePrimaryRequest r, CancellationToken ct)
    {
        var sap = await db.SapCustomers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == r.SapCustomerId, ct) ?? throw new NotFoundException("SAP customer not found. Synchronise it from SAP first.");
        if (await db.PrimaryCustomers.AnyAsync(p => p.Id == sap.Id, ct)) throw new ConflictException("This customer already has a portal account.");

        if (PasswordPolicy.Validate(r.Password, r.UserName?.Trim() ?? "", auth.Value.MinPasswordLength) is { } problem) throw new AppException(problem);
        var customer = new PrimaryCustomer { Id = sap.Id, DisplayName = sap.CardName, IsPortalEnabled = true, CreatedByUserId = current.UserId };
        db.PrimaryCustomers.Add(customer);
        await db.SaveChangesAsync(ct);
        try
        {
            await users.CreateAsync(new CreateUserRequest(r.UserName ?? "", r.Email ?? "", r.DisplayName ?? "", r.Password ?? "",
                PortalUserType.PrimaryCustomer, customer.Id, null, null, r.Mobile), current.UserId, current.UserName, ct);
        }
        catch
        {
            db.PrimaryCustomers.Remove(customer);   // do not leave a tenant without a login behind
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        await audit.LogAsync(AuditAction.Create, "PrimaryCustomer", customer.Id.ToString(), current.UserId, current.UserName, customer.Id, newValues: new { customer.DisplayName }, ct: ct);
        return Created($"/api/customers/{customer.Id}", new CustomerRow(customer.Id, customer.DisplayName, true, 0, 0, 0));
    }

    [HttpPut("{id:int}/portal-enabled")]
    public async Task<IActionResult> SetEnabled(int id, PortalEnabledRequest r, CancellationToken ct)
    {
        var c = await db.PrimaryCustomers.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Customer not found.");
        var was = c.IsPortalEnabled;
        c.IsPortalEnabled = r.Enabled; c.UpdatedAtUtc = DateTime.UtcNow; c.UpdatedByUserId = current.UserId;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditAction.Update, "PrimaryCustomer", id.ToString(), current.UserId, current.UserName, id, new { IsPortalEnabled = was }, new { r.Enabled }, ct);
        return NoContent();
    }
}

