using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;

namespace QRPortal.Api.Services.Qr;

/// <summary>Named transaction-scoped application locks (sp_getapplock). Released automatically at commit or rollback.</summary>
public static class QrLocks
{
    public static async Task AcquireAsync(AppDbContext db, string resource, CancellationToken ct, int timeoutMs = 30000)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("An application lock needs an open transaction.");
        await db.Database.ExecuteSqlRawAsync(
            "DECLARE @r int; EXEC @r = sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {1}; " +
            "IF @r < 0 THROW 51000, 'QR generation is busy. Try again in a moment.', 1;", [resource, timeoutMs], ct);
    }
}
