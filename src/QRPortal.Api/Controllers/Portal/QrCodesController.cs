using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Documents;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Api.Controllers.Portal;

/// <summary>QR registry and the shared QR detail page (with the four document folders). Read-only here.</summary>
[ApiController]
[Route("api/qr-codes")]
[Authorize(Policy = Policies.PortalData)]
public sealed class QrCodesController(AppDbContext db, IDataScope scope, ICurrentUser user, IOptions<DocumentOptions> documents, IDocumentUploadService uploads, IQrTokenService tokens) : ControllerBase
{
    private const string NotApplicable = "Not applicable";

    [HttpGet]
    public async Task<PagedResult<QrRow>> List(string? q, string? customer, string? salesOrder, string? dispatch, string? fg, string? panel, string? origin,
        int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var dispatches = scope.Dispatches();
        // Sales-order-less QR codes have no order or line, so those joins are optional; the customer comes from the batch's tenant.
        var query = from p in scope.Panels()
                    join h in db.QrHeaders on p.QrHeaderId equals h.Id
                    join c in db.SapCustomers on h.PrimaryCustomerId equals c.Id
                    join o0 in db.SapSalesOrders on h.SalesOrderId equals o0.Id into oj
                    from o in oj.DefaultIfEmpty()
                    join l0 in db.SapSalesOrderLines on h.SalesOrderLineId equals l0.Id into lj
                    from l in lj.DefaultIfEmpty()
                    join i0 in db.SapItems on h.ItemId equals i0.Id into ij
                    from i in ij.DefaultIfEmpty()
                    select new
                    {
                        p, h.FgCode, h.SourceType,
                        Customer = o != null ? o.CardName : c.CardName,
                        DocNum = o != null ? (int?)o.DocNum : null,
                        SoId = o != null ? (int?)o.Id : null,
                        Description = l != null ? l.ItemDescription : i.ItemName,
                        Da = dispatches.Where(d => db.DispatchAdviceLines.Any(x => x.QrPanelId == p.Id && x.DispatchAdviceId == d.Id))
                            .Select(d => d.AdviceNo).FirstOrDefault(),
                    };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(x => x.p.QrCode.Contains(s) || (x.p.PanelCode != null && x.p.PanelCode.Contains(s)) || x.FgCode.Contains(s) ||
                x.Customer.Contains(s) || (x.DocNum != null && x.DocNum.Value.ToString().Contains(s)) || (x.Da != null && x.Da.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(customer)) query = query.Where(x => x.Customer.Contains(customer.Trim()));
        if (!string.IsNullOrWhiteSpace(salesOrder)) query = query.Where(x => x.DocNum != null && x.DocNum.Value.ToString().Contains(salesOrder.Trim()));
        if (!string.IsNullOrWhiteSpace(dispatch)) query = query.Where(x => x.Da != null && x.Da.Contains(dispatch.Trim()));
        if (!string.IsNullOrWhiteSpace(fg)) query = query.Where(x => x.FgCode.Contains(fg.Trim()));
        if (!string.IsNullOrWhiteSpace(panel)) query = query.Where(x => x.p.QrCode.Contains(panel.Trim()) || (x.p.PanelCode != null && x.p.PanelCode.Contains(panel.Trim())));
        if (Enum.TryParse<QrOrigin>(origin, true, out var o2)) query = query.Where(x => x.SourceType == o2);

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.p.CreatedAtUtc).ThenBy(x => x.p.QrCode).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.p.Id, x.p.QrCode, x.p.PanelCode, x.FgCode, x.Description, x.Customer, x.DocNum, x.Da, x.p.Status, x.p.CreatedAtUtc, x.SourceType,
                Lock = db.AsBuiltLocks.Where(a => a.SalesOrderId == x.SoId).Select(a => (AsBuiltStatus?)a.Status).FirstOrDefault(),
            }).ToListAsync(ct);
        return new(rows.Select(r => new QrRow(r.Id, r.QrCode, r.PanelCode, r.FgCode, r.Description, r.Customer, r.DocNum, r.Da,
            r.Status.ToString(), r.CreatedAtUtc, r.SourceType == QrOrigin.SalesOrderLess ? NotApplicable : OrdersController.AsBuilt(r.Lock), r.SourceType.ToString())).ToList(),
            total, page, pageSize);
    }

    /// <summary>QR detail. A panel outside the caller's scope is a 404, so ids cannot be used to probe other customers.</summary>
    [HttpGet("{id:long}")]
    public async Task<QrDetailDto> Detail(long id, CancellationToken ct)
    {
        var dispatches = scope.Dispatches();
        var r = await (from p in scope.Panels().Where(x => x.Id == id)
                       join h in db.QrHeaders on p.QrHeaderId equals h.Id
                       join c in db.SapCustomers on h.PrimaryCustomerId equals c.Id
                       join o0 in db.SapSalesOrders on h.SalesOrderId equals o0.Id into oj
                       from o in oj.DefaultIfEmpty()
                       join l0 in db.SapSalesOrderLines on h.SalesOrderLineId equals l0.Id into lj
                       from l in lj.DefaultIfEmpty()
                       join i0 in db.SapItems on h.ItemId equals i0.Id into ij
                       from i in ij.DefaultIfEmpty()
                       select new
                       {
                           p.Id, p.QrCode, p.PanelCode, p.QrHeaderId, p.SequenceNo, p.Status, p.CreatedAtUtc, p.DeliveryNoteLineId, h.PanelCount, h.FgCode, h.SourceType,
                           UnitPrice = l != null ? l.UnitPrice : null,
                           Currency = l != null ? (l.PriceCurrency ?? (o != null ? o.DocCurrency : null)) : null,
                           Description = l != null ? l.ItemDescription : i.ItemName,
                           ItemId = h.ItemId ?? (l != null ? l.ItemId : null),
                           DocNum = o != null ? (int?)o.DocNum : null,
                           Customer = o != null ? o.CardName : c.CardName,
                           Project = o != null ? o.Project : null,
                           SoId = o != null ? (int?)o.Id : null,
                           Da = dispatches.Where(d => db.DispatchAdviceLines.Any(x => x.QrPanelId == p.Id && x.DispatchAdviceId == d.Id))
                               .Select(d => d.AdviceNo).FirstOrDefault(),
                           Lock = db.AsBuiltLocks.Where(a => o != null && a.SalesOrderId == o.Id).Select(a => (AsBuiltStatus?)a.Status).FirstOrDefault(),
                       }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("QR code not found.");

        string? productType = null;
        if (r.ItemId is { } itemId)
            productType = await (from i in db.SapItems join g in db.SapItemGroups on i.ItemsGroupCode equals g.GroupNumber
                                 where i.Id == itemId select g.GroupName).FirstOrDefaultAsync(ct);

        var delivery = await QrDeliveryInfo.LoadAsync(db, r.DeliveryNoteLineId, ct);
        var showPrice = !user.IsSecondaryCustomer;   // same rule as the order pages: secondary customers never see prices
        var maps = await scope.DocumentMaps().Where(m => m.QrPanelId == id || (m.QrPanelId == null && m.QrHeaderId == r.QrHeaderId)).ToListAsync(ct);
        var docIds = maps.Select(m => m.DocumentId).Distinct().ToList();
        var docs = await db.Documents.AsNoTracking().Where(d => docIds.Contains(d.Id)).ToListAsync(ct);
        var versions = await db.DocumentVersions.AsNoTracking().Where(v => docIds.Contains(v.DocumentId)).OrderByDescending(v => v.VersionNo).ToListAsync(ct);
        var userIds = versions.Where(v => v.UploadedByUserId != null).Select(v => v.UploadedByUserId!.Value).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var types = await db.DocumentTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Id).ToListAsync(ct);

        var folders = types.Select(t =>
        {
            var list = docs.Where(d => d.DocumentTypeId == t.Id).Select(d =>
            {
                var vs = versions.Where(v => v.DocumentId == d.Id).ToList();
                var cur = vs.FirstOrDefault(v => v.IsCurrent) ?? vs.FirstOrDefault();
                var visible = maps.Any(m => m.DocumentId == d.Id && m.IsVisibleToCustomer);
                return new DocumentDto(d.Id, d.Title, cur is null ? "Pending" : "Uploaded", cur?.UploadedAtUtc ?? d.CreatedAtUtc,
                    cur?.UploadedByUserId is { } u && names.TryGetValue(u, out var n) ? n : null, visible,
                    vs.Select(v => new DocumentVersionDto(v.VersionNo, v.FileName, v.FileSizeBytes, v.UploadedAtUtc,
                        v.UploadedByUserId is { } uu && names.TryGetValue(uu, out var nn) ? nn : null, v.ChangeNote, v.IsCurrent)).ToList());
            }).ToList();
            return new FolderDto(t.Id, t.Name, list.Count > 0 ? "Available" : "Pending", list);
        }).ToList();

        var canDownload = await scope.CanDownloadQrAsync(ct);
        var perms = new QrPermissions(
            CanUpload: user.IsAdministrator || user.IsPrimaryCustomer,   // secondary uploads need an explicit grant that the schema does not hold yet
            CanDownloadQr: canDownload,
            CanManage: user.IsAdministrator,
            ReadOnly: user.IsAuditor);
        return new QrDetailDto(r.Id, r.QrCode, r.PanelCode, r.FgCode, r.Description, productType, r.Customer, r.DocNum, r.Da, r.Project,
            $"{r.SequenceNo} of {r.PanelCount}", r.CreatedAtUtc, r.Status.ToString(),
            r.SourceType == QrOrigin.SalesOrderLess ? NotApplicable : OrdersController.AsBuilt(r.Lock), folders, perms, r.SourceType.ToString(),
            delivery?.DeliveryDate, delivery?.DeliveryNo, showPrice ? r.UnitPrice : null, showPrice ? r.Currency : null);
    }

    /// <summary>
    /// Generation and lifecycle history of one QR code (who, when, why; includes the reason of a sales-order-less QR). Staff only:
    /// the notes can hold internal reasons, so customers do not see them.
    /// </summary>
    [HttpGet("{id:long}/history")]
    [Authorize(Policy = Policies.ReadAll)]
    public async Task<IReadOnlyList<QrHistoryRow>> History(long id, CancellationToken ct)
    {
        if (!await scope.Panels().AnyAsync(p => p.Id == id, ct)) throw new NotFoundException("QR code not found.");
        var rows = await (from h in db.QrPanelHistories.AsNoTracking().Where(x => x.QrPanelId == id)
                          join u0 in db.Users.AsNoTracking() on h.ActorUserId equals u0.Id into uj
                          from u in uj.DefaultIfEmpty()
                          orderby h.OccurredAtUtc, h.Id
                          select new { h, Actor = u == null ? null : u.DisplayName }).ToListAsync(ct);
        return rows.Select(x => new QrHistoryRow(x.h.Id, x.h.OccurredAtUtc, x.h.Event.ToString(), x.h.FromStatus?.ToString(), x.h.ToStatus?.ToString(),
            x.Actor ?? (x.h.ActorKind == ActorKind.System ? "System" : "Unknown user"), x.h.Note, x.h.GenerationRunId, x.h.PrintBatchId, x.h.DispatchAdviceId)).ToList();
    }

    /// <summary>
    /// The QR image (SVG) of one QR code. It encodes only the secure scan URL {Qr:PublicBaseUrl}/qr/{token}, nothing else.
    /// Needs download permission; a voided (invalidated) QR code has no image.
    /// </summary>
    [HttpGet("{id:long}/qr.svg")]
    public async Task<IActionResult> QrImage(long id, CancellationToken ct)
    {
        if (!await scope.CanDownloadQrAsync(ct)) throw new ForbiddenException("You do not have permission to download QR codes.");
        var panel = await scope.Panels().Where(p => p.Id == id).Select(p => new { p.QrToken, p.Status }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("QR code not found.");
        if (panel.Status == PanelStatus.Voided) throw new ConflictException("This QR code has been invalidated and cannot be downloaded or printed.");
        var url = tokens.BuildUrl(panel.QrToken);   // 409 with a clear message when Qr:PublicBaseUrl is not configured
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCoder.QRCodeGenerator.ECCLevel.Q);
        var svg = new QRCoder.SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", true);
        Response.Headers.CacheControl = "private, no-store";
        return Content(svg, "image/svg+xml");
    }

    /// <summary>What the upload dialog may offer: size limit and file types. One source for the screen and the API.</summary>
    [HttpGet("upload-rules")]
    public object UploadRules() => new { maxFileSizeBytes = documents.Value.MaxFileSizeBytes, allowedExtensions = documents.Value.NormalizedExtensions };

    public sealed class UploadDocumentForm
    {
        public int FolderTypeId { get; set; }
        public string? Title { get; set; }
        public string? ChangeNote { get; set; }
        public bool VisibleToCustomer { get; set; } = true;
        public IFormFile? File { get; set; }
    }

    /// <summary>
    /// Upload into one of the four folders of a QR code. Everything is validated here (access, folder, title, size, type);
    /// storing the file is <see cref="IDocumentUploadService"/>, which answers 501 until document storage is built.
    /// </summary>
    [HttpPost("{id:long}/documents")]
    [Consumes("multipart/form-data")]
    public async Task<DocumentUploadResult> Upload(long id, [FromForm] UploadDocumentForm form, CancellationToken ct)
    {
        if (user.IsAuditor) throw new ForbiddenException("Auditors have read-only access.");
        if (!(user.IsAdministrator || user.IsPrimaryCustomer)) throw new ForbiddenException("You cannot upload documents.");
        if (!await scope.Panels().AnyAsync(p => p.Id == id, ct)) throw new NotFoundException("QR code not found.");

        if (!await db.DocumentTypes.AnyAsync(t => t.Id == form.FolderTypeId && t.IsActive, ct)) throw new FieldException("folderTypeId", "Choose one of the document folders.");
        var title = (form.Title ?? "").Trim();
        if (title.Length == 0) throw new FieldException("title", "A document title is required.");
        if (title.Length > 200) throw new FieldException("title", "The title can be at most 200 characters.");
        var note = string.IsNullOrWhiteSpace(form.ChangeNote) ? null : form.ChangeNote.Trim();
        if (note is { Length: > 500 }) throw new FieldException("changeNote", "The change note can be at most 500 characters.");

        var file = form.File;
        if (file is null || file.Length == 0) throw new FieldException("file", "Choose a file to upload.");
        var rules = documents.Value;
        if (file.Length > rules.MaxFileSizeBytes) throw new FieldException("file", $"The file is larger than the {rules.MaxFileSizeMb} MB limit.");
        var fileName = Path.GetFileName(file.FileName);
        if (!rules.NormalizedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant()))
            throw new FieldException("file", "This file type is not allowed. Allowed: " + string.Join(", ", rules.NormalizedExtensions) + ".");

        await using var content = file.OpenReadStream();
        return await uploads.UploadAsync(new DocumentUploadRequest(id, form.FolderTypeId, title, note, form.VisibleToCustomer, fileName, file.ContentType, file.Length, content), ct);
    }
}
