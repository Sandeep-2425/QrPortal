using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>
/// History. Administrator and Auditor see everything; a primary customer sees their own tenant's activity; a secondary
/// customer sees only their own actions (FRD section 12: "own activity"). Always read-only.
/// </summary>
[ApiController]
[Route("api/audit")]
[Authorize(Policy = Policies.PortalData)]
public sealed class AuditController(AppDbContext db, ICurrentUser user) : ControllerBase
{
    private bool SeesAll => user.IsAdministrator || user.IsAuditor;

    [HttpGet]
    public async Task<PagedResult<AuditRow>> List(string? q, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!SeesAll)
            query = user.IsPrimaryCustomer && user.PrimaryCustomerId is { } pc ? query.Where(a => a.PrimaryCustomerId == pc)
                  : user.IsSecondaryCustomer && user.UserId is { } uid ? query.Where(a => a.UserId == uid)
                  : query.Where(_ => false);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(a => (a.UserName != null && a.UserName.Contains(s)) || a.EntityName.Contains(s) || (a.EntityId != null && a.EntityId.Contains(s)));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(a => new AuditRow(a.Id, a.OccurredAtUtc, a.UserName, a.Action.ToString(), a.EntityName, a.EntityId, a.NewValues,
            SeesAll ? a.IpAddress : null, AuditMessages.Describe(a.Action, a.EntityName, a.OldValues, a.NewValues))).ToList(), total, page, pageSize);
    }

    [HttpGet("scans")]
    [Authorize(Policy = Policies.ReadAll)]
    public async Task<PagedResult<ScanRow>> Scans(int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from s in db.QrScanLogs.AsNoTracking()
                    join p in db.QrPanels on s.QrPanelId equals p.Id into pj
                    from p in pj.DefaultIfEmpty()
                    select new { s, Qr = p.QrCode };
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.s.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(x => new ScanRow(x.s.Id, x.s.ScannedAtUtc, x.Qr, x.s.Result.ToString(), x.s.IpAddress)).ToList(), total, page, pageSize);
    }

    [HttpGet("downloads")]
    [Authorize(Policy = Policies.ReadAll)]
    public async Task<PagedResult<DownloadRow>> Downloads(int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = from a in db.DocumentAccessLogs.AsNoTracking()
                    join d in db.Documents on a.DocumentId equals d.Id
                    join p in db.QrPanels on a.QrPanelId equals p.Id into pj
                    from p in pj.DefaultIfEmpty()
                    join u in db.Users on a.UserId equals u.Id into uj
                    from u in uj.DefaultIfEmpty()
                    select new { a, d.Title, Qr = p.QrCode, User = u.UserName };
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(x => new DownloadRow(x.a.Id, x.a.AccessedAtUtc, x.Title, x.Qr, x.a.Action.ToString(), x.a.Result.ToString(), x.User)).ToList(), total, page, pageSize);
    }
}
