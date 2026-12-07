using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>Document status per QR code (uploaded vs remaining per folder) and the downloadable reports.</summary>
[ApiController]
[Route("api")]
[Authorize(Policy = Policies.PortalData)]
public sealed class DocumentStatusController(AppDbContext db, IDataScope scope, ICurrentUser user) : ControllerBase
{
    [HttpGet("documents/status")]
    public async Task<PagedResult<DocumentStatusRow>> Status(string? q, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var panels = Filter(q);
        var total = await panels.CountAsync(ct);
        var slice = await panels.OrderBy(x => x.PanelId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(await Build(slice, ct), total, page, pageSize);
    }

    /// <summary>The FRD asks for an Excel report; a UTF-8 CSV (opens directly in Excel) is produced until an .xlsx writer is added.</summary>
    [HttpGet("reports/document-status.csv")]
    public async Task<IActionResult> StatusCsv(CancellationToken ct)
    {
        EnsureReportAllowed();
        var rows = await Build(await Filter(null).OrderBy(x => x.PanelId).Take(50000).ToListAsync(ct), ct);
        var folderNames = rows.SelectMany(r => r.Folders.Keys).Distinct().OrderBy(x => x).ToList();
        var sb = new StringBuilder("\uFEFF");
        sb.AppendLine(Csv(["QR code", "FG code", "Customer", "Sales order", ..folderNames, "Uploaded", "Remaining"]));
        foreach (var r in rows)
            sb.AppendLine(Csv([r.QrCode, r.FgCode, r.CustomerName, r.SalesOrderNo.ToString(), ..folderNames.Select(f => r.Folders.GetValueOrDefault(f, "Pending")),
                r.Uploaded.ToString(), r.Remaining.ToString()]));
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "document-status.csv");
    }

    [HttpGet("reports/qr-register.csv")]
    public async Task<IActionResult> QrRegisterCsv(CancellationToken ct)
    {
        EnsureReportAllowed();
        var rows = await Filter(null).OrderBy(x => x.PanelId).Take(50000).ToListAsync(ct);
        var sb = new StringBuilder("\uFEFF");
        sb.AppendLine(Csv(["QR code", "Panel ID", "FG code", "Customer", "Sales order", "Status", "Generated (UTC)"]));
        foreach (var x in rows)
            sb.AppendLine(Csv([x.QrCode, x.PanelCode ?? "", x.ItemCode, x.Customer, x.SalesOrderNo.ToString(), x.Status.ToString(), x.CreatedAtUtc.ToString("u")]));
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "qr-register.csv");
    }

    [HttpGet("reports")]
    public object Catalog() => new[]
    {
        new { key = "document-status", name = "Document status (uploaded vs remaining per folder)", available = true, url = "/api/reports/document-status.csv" },
        new { key = "qr-register", name = "QR register (all QR codes in scope)", available = true, url = "/api/reports/qr-register.csv" },
        new { key = "sales-order-wise", name = "Sales order-wise QR report", available = false, url = (string?)null },
        new { key = "dispatch-wise", name = "Dispatch-wise QR report", available = false, url = (string?)null },
        new { key = "pending-qr", name = "Pending QR report", available = false, url = (string?)null },
        new { key = "as-built", name = "As-built status and special approvals", available = false, url = (string?)null },
        new { key = "qr-scan", name = "QR scan history", available = false, url = (string?)null },
        new { key = "document-download", name = "Document download history", available = false, url = (string?)null },
    };

    private void EnsureReportAllowed()
    {
        if (user.IsSecondaryCustomer) throw new Exceptions.ForbiddenException("Reports are not available to this account.");
    }

    private IQueryable<Row> Filter(string? q)
    {
        var query = from p in scope.Panels()
                    join h in db.QrHeaders on p.QrHeaderId equals h.Id
                    join o in db.SapSalesOrders on h.SalesOrderId equals o.Id
                    join l in db.SapSalesOrderLines on h.SalesOrderLineId equals l.Id
                    select new Row { PanelId = p.Id, QrCode = p.QrCode, PanelCode = p.PanelCode, HeaderId = p.QrHeaderId, Status = p.Status, CreatedAtUtc = p.CreatedAtUtc, Customer = o.CardName, SalesOrderNo = o.DocNum, ItemCode = l.ItemCode };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.QrCode.Contains(s) || x.ItemCode.Contains(s) || x.Customer.Contains(s) || x.SalesOrderNo.ToString().Contains(s));
        }
        return query;
    }

    private async Task<List<DocumentStatusRow>> Build(List<Row> slice, CancellationToken ct)
    {
        var types = await db.DocumentTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync(ct);
        var headerIds = slice.Select(x => x.HeaderId).Distinct().ToList();
        var maps = await scope.DocumentMaps().Where(m => headerIds.Contains(m.QrHeaderId)).Select(m => new { m.QrHeaderId, m.QrPanelId, m.DocumentId }).ToListAsync(ct);
        var docTypes = await db.Documents.AsNoTracking().Where(d => maps.Select(m => m.DocumentId).Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.DocumentTypeId, ct);
        return slice.Select(x =>
        {
            var folders = types.ToDictionary(t => t.Name, t =>
                maps.Any(m => m.QrHeaderId == x.HeaderId && (m.QrPanelId == null || m.QrPanelId == x.PanelId) &&
                    docTypes.TryGetValue(m.DocumentId, out var dt) && dt == t.Id) ? "Uploaded" : "Pending");
            var up = folders.Count(f => f.Value == "Uploaded");
            return new DocumentStatusRow(x.PanelId, x.QrCode, x.ItemCode, x.Customer, x.SalesOrderNo, up, folders.Count - up, folders);
        }).ToList();
    }

    private sealed class Row
    {
        public long PanelId { get; set; } public string QrCode { get; set; } = ""; public string? PanelCode { get; set; } public int HeaderId { get; set; }
        public PanelStatus Status { get; set; } public DateTime CreatedAtUtc { get; set; } public string Customer { get; set; } = "";
        public int SalesOrderNo { get; set; } public string ItemCode { get; set; } = "";
    }

    /// <summary>RFC 4180 quoting plus a guard against spreadsheet formula injection (=, +, -, @ at the start of a cell).</summary>
    private static string Csv(IEnumerable<string> cells) => string.Join(",", cells.Select(c =>
    {
        c ??= "";
        if (c.Length > 0 && "=+-@\t\r".Contains(c[0])) c = "'" + c;
        return "\"" + c.Replace("\"", "\"\"") + "\"";
    }));
}
