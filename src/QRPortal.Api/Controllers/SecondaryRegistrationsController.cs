using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers;

/// <summary>
/// Review of Secondary Customer self-registrations by their primary customer (and by an administrator, who can also use
/// /api/registrations). The service limits a primary customer to registrations that named it; any other id is a 404.
/// Auditors and secondary customers are refused by the policy.
/// </summary>
[ApiController]
[Route("api/secondary-registrations")]
[Authorize(Policy = Policies.AdminOrPrimary)]
public sealed class SecondaryRegistrationsController(IRegistrationService registrations, ICurrentUser current,
    QRPortal.Api.Data.AppDbContext db) : ControllerBase
{
    /// <summary>status = PendingApproval | Approved | Rejected; omitted = all (pending first).</summary>
    [HttpGet]
    public async Task<IReadOnlyList<RegistrationRow>> List([FromQuery] string? status, CancellationToken ct)
    {
        RegistrationStatus? s = null;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            s = Enum.TryParse<RegistrationStatus>(status, true, out var parsed) ? parsed : throw new AppException("Unknown status.");
        var rows = await registrations.ListAsync(s, ct);
        return current.IsAdministrator ? rows.Where(r => r.Type == PortalNames.SecondaryCustomer).ToList() : rows;
    }

    [HttpGet("counts")]
    public async Task<RegistrationCounts> Counts(CancellationToken ct)
    {
        if (!current.IsAdministrator) return await registrations.CountsAsync(ct);
        var rows = await registrations.ListAsync(null, ct);
        var sec = rows.Where(r => r.Type == PortalNames.SecondaryCustomer).ToList();
        return new RegistrationCounts(sec.Count(r => r.Status == "PendingApproval"), sec.Count(r => r.Status == "Approved"), sec.Count(r => r.Status == "Rejected"));
    }

    /// <summary>SAP ship-tos of the registration's primary customer, to link when approving.</summary>
    [HttpGet("{id:int}/ship-tos")]
    public async Task<IReadOnlyList<ShipToOption>> ShipTos(int id, CancellationToken ct)
    {
        var reg = (await registrations.ListAsync(null, ct)).FirstOrDefault(r => r.Id == id && r.Type == PortalNames.SecondaryCustomer)
            ?? throw new NotFoundException("Registration not found.");
        return reg.PrimaryCustomerId is { } pid ? await ShipToLinks.OptionsAsync(db, pid, ct) : [];
    }

    [HttpGet("{id:int}/history")]
    public Task<IReadOnlyList<RegistrationEvent>> History(int id, CancellationToken ct) => registrations.HistoryAsync(id, ct);

    [HttpPost("{id:int}/approve")]
    public async Task<RegistrationRow> Approve(int id, ApproveRegistrationRequest request, CancellationToken ct)
    {
        await EnsureSecondary(id, ct);
        return await registrations.ApproveAsync(id, request, ct);
    }

    [HttpPost("{id:int}/reject")]
    public async Task<RegistrationRow> Reject(int id, RejectRegistrationRequest request, CancellationToken ct)
    {
        await EnsureSecondary(id, ct);
        return await registrations.RejectAsync(id, request, ct);
    }

    /// <summary>This controller handles secondary registrations only (an administrator reviews the other types under /api/registrations).</summary>
    private async Task EnsureSecondary(int id, CancellationToken ct)
    {
        if (!current.IsAdministrator) return;                          // the service already limits a primary customer to its secondaries
        if (!(await registrations.ListAsync(null, ct)).Any(r => r.Id == id && r.Type == PortalNames.SecondaryCustomer))
            throw new NotFoundException("Registration not found.");
    }
}
