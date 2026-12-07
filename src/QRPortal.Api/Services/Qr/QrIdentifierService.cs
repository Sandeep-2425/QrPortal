using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;

namespace QRPortal.Api.Services.Qr;

/// <summary>
/// Issues the two human-readable identifiers of a panel:
///   QR code  "QR" + 10 digits, one global SQL SEQUENCE (app.QrCodeNo). No lock needed; gaps are acceptable.
///   Panel id "&lt;FG code&gt;-0001" numbered per FG code from app.FgPanelSequence. The counter row is locked until the caller's
///   transaction ends, so concurrent runs for the same FG queue up, and a rolled-back run leaves no gap.
/// </summary>
public interface IQrIdentifierService
{
    /// <summary>Reserves <paramref name="count"/> consecutive QR numbers and returns the first.</summary>
    Task<long> ReserveQrNumbersAsync(int count, CancellationToken ct);

    /// <summary>Reserves <paramref name="count"/> consecutive panel numbers for the FG and returns the first. Must run inside a transaction.</summary>
    Task<int> ReservePanelNumbersAsync(string fgCode, int count, CancellationToken ct);
}

public static class QrIdentifiers
{
    public static string QrCode(long number) => "QR" + number.ToString("D10");
    /// <summary>Four digits minimum; a FG with more than 9999 panels simply gets longer numbers.</summary>
    public static string PanelCode(string fgCode, int number) => $"{fgCode}-{number:D4}";
}

public sealed class QrIdentifierService(AppDbContext db) : IQrIdentifierService
{
    public async Task<long> ReserveQrNumbersAsync(int count, CancellationToken ct)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        var first = new SqlParameter("@first", SqlDbType.Variant) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC sys.sp_sequence_get_range @sequence_name = N'app.QrCodeNo', @range_size = @n, @range_first_value = @first OUTPUT;",
            [new SqlParameter("@n", count), first], ct);
        return Convert.ToInt64(first.Value);
    }

    public async Task<int> ReservePanelNumbersAsync(string fgCode, int count, CancellationToken ct)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        if (string.IsNullOrWhiteSpace(fgCode)) throw new ArgumentException("FG code is required.", nameof(fgCode));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Panel numbers must be reserved inside the generation transaction.");
        // One statement: lock the FG's counter row (or create it) and move it forward; returns the LastNo before the move.
        var before = await db.Database.SqlQueryRaw<int>(@"
MERGE [app].[FgPanelSequence] WITH (HOLDLOCK) AS t
USING (SELECT @f AS FgCode) AS s ON t.FgCode = s.FgCode
WHEN MATCHED THEN UPDATE SET LastNo = t.LastNo + @n, UpdatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (FgCode, LastNo) VALUES (@f, @n)
OUTPUT inserted.LastNo - @n AS [Value];",
            new SqlParameter("@f", SqlDbType.NVarChar, 50) { Value = fgCode }, new SqlParameter("@n", count)).ToListAsync(ct);
        return before[0] + 1;
    }
}
