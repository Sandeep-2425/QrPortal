using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;

namespace QRPortal.Api.Services.Qr;

/// <summary>The SAP delivery a panel was generated for: what the scan page and the QR detail page show as delivery number and date.</summary>
public sealed record QrDeliveryInfo(int DeliveryNo, DateOnly DeliveryDate)
{
    public static async Task<QrDeliveryInfo?> LoadAsync(AppDbContext db, int? deliveryNoteLineId, CancellationToken ct)
    {
        if (deliveryNoteLineId is not { } id) return null;
        return await (from d in db.SapDeliveryNoteLines.AsNoTracking()
                      join n in db.SapDeliveryNotes.AsNoTracking() on d.DeliveryNoteId equals n.Id
                      where d.Id == id
                      select new QrDeliveryInfo(n.DocNum, n.DocDate)).FirstOrDefaultAsync(ct);
    }
}
