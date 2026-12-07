using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;

namespace QRPortal.Api.Controllers;

/// <summary>
/// Self-registration (public, rate-limited) and its review by an administrator.
/// Three kinds of account can be requested: Primary Customer, Auditor and Secondary Customer (under a primary customer it names).
/// There is no endpoint, field or role value that registers an Administrator. Secondary Customer requests are also reviewed by
/// their primary customer, through SecondaryRegistrationsController.
/// </summary>
[ApiController]
[Route("api/registrations")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class RegistrationsController(IRegistrationService registrations) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("register")]
    [HttpPost("primary-customer")]
    public async Task<ActionResult<RegistrationResult>> RegisterPrimaryCustomer(PrimaryRegistrationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await registrations.RegisterPrimaryCustomerAsync(request, ct));

    [AllowAnonymous]
    [EnableRateLimiting("register")]
    [HttpPost("auditor")]
    public async Task<ActionResult<RegistrationResult>> RegisterAuditor(AuditorRegistrationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await registrations.RegisterAuditorAsync(request, ct));

    [AllowAnonymous]
    [EnableRateLimiting("register")]
    [HttpPost("secondary-customer")]
    public async Task<ActionResult<RegistrationResult>> RegisterSecondaryCustomer(SecondaryRegistrationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await registrations.RegisterSecondaryCustomerAsync(request, ct));

    /// <summary>Public, for the secondary registration form: primary customers whose name contains q (3+ characters, 10 results, names only).</summary>
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    [HttpGet("primary-customers")]
    public Task<IReadOnlyList<PrimaryCustomerChoice>> FindPrimaryCustomers([FromQuery] string? q, CancellationToken ct) =>
        registrations.FindPrimaryCustomersAsync(q, ct);

    [HttpGet("{id:int}/history")]
    public Task<IReadOnlyList<RegistrationEvent>> History(int id, CancellationToken ct) => registrations.HistoryAsync(id, ct);

    /// <summary>Self-registered accounts. status = PendingApproval | Approved | Rejected; omitted = all (pending first).</summary>
    [HttpGet]
    public async Task<IReadOnlyList<RegistrationRow>> List([FromQuery] string? status, CancellationToken ct)
    {
        RegistrationStatus? s = null;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            s = Enum.TryParse<RegistrationStatus>(status, true, out var parsed) ? parsed : throw new AppException("Unknown status.");
        return await registrations.ListAsync(s, ct);
    }

    [HttpGet("counts")]
    public Task<RegistrationCounts> Counts(CancellationToken ct) => registrations.CountsAsync(ct);

    [HttpPost("{id:int}/approve")]
    public Task<RegistrationRow> Approve(int id, ApproveRegistrationRequest request, CancellationToken ct) =>
        registrations.ApproveAsync(id, request, ct);

    [HttpPost("{id:int}/reject")]
    public Task<RegistrationRow> Reject(int id, RejectRegistrationRequest request, CancellationToken ct) =>
        registrations.RejectAsync(id, request, ct);
}
