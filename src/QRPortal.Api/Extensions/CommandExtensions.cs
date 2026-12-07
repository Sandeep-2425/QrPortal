using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.Integration.SalesOrders;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Extensions;

public static class CommandExtensions
{
    /// <summary>
    /// One-off admin commands run instead of the web server:
    ///   dotnet run -- create-admin --username NAME --email ADDR [--name "Display Name"]
    /// The password comes from env var QRPORTAL_ADMIN_PASSWORD or a masked prompt, never from the command line.
    /// Returns true when a command was handled (the host must then exit).
    /// </summary>
    public static async Task<bool> RunCommandsAsync(this WebApplication app, string[] args)
    {
        if (args.Length > 0 && args[0] == "sync-sales-orders") { await SyncSalesOrdersAsync(app, args); return true; }
        if (args.Length == 0 || args[0] != "create-admin") return false;

        string? Arg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var userName = Arg("--username");
        var email = Arg("--email");
        if (userName is null || email is null)
        {
            Console.Error.WriteLine("Usage: create-admin --username NAME --email ADDR [--name \"Display Name\"]");
            Environment.ExitCode = 2;
            return true;
        }

        var password = Environment.GetEnvironmentVariable("QRPORTAL_ADMIN_PASSWORD") ?? ReadMasked("Password: ");
        using var scope = app.Services.CreateScope();
        try
        {
            var created = await scope.ServiceProvider.GetRequiredService<IUserService>().CreateAsync(
                new CreateUserRequest(userName, email, Arg("--name") ?? userName, password, PortalUserType.Internal,
                    null, null, [RoleNames.Administrator]), actorUserId: null, actorUserName: "bootstrap", CancellationToken.None);
            Console.WriteLine($"Created administrator '{created.UserName}' (id {created.Id}).");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed: {ex.Message}");
            Environment.ExitCode = 1;
        }
        return true;
    }

    /// <summary>
    ///   dotnet run -- sync-sales-orders [--full]
    /// Imports from the configured Sales Order source into the sap.* mirror and prints one line per object type.
    /// Incremental by default (rows changed since the last run); --full re-reads everything.
    /// </summary>
    private static async Task SyncSalesOrdersAsync(WebApplication app, string[] args)
    {
        var mode = args.Contains("--full") ? SyncMode.Full : SyncMode.Incremental;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        try
        {
            var check = await sp.GetRequiredService<ISalesOrderSource>().CheckAsync(CancellationToken.None);
            if (!check.Reachable) { Console.Error.WriteLine("Sales Order source not available: " + check.Message); Environment.ExitCode = 1; return; }
            var ids = await sp.GetRequiredService<ISalesOrderImporter>().RunAsync(mode, "command line", CancellationToken.None);
            var db = sp.GetRequiredService<Data.AppDbContext>();
            var runs = db.SapSyncRuns.Where(r => ids.Contains(r.Id)).OrderBy(r => r.Id).ToList();
            foreach (var r in runs)
                Console.WriteLine($"{r.ObjectType,-13} {r.Status,-16} {r.Mode,-12} fetched {r.RecordsFetched,7}  inserted {r.RecordsInserted,7}  " +
                    $"updated {r.RecordsUpdated,7}  unchanged {r.RecordsUnchanged,7}  failed {r.RecordsFailed,5}" + (r.ErrorSummary is null ? "" : "  " + r.ErrorSummary));
            if (runs.Any(r => r.Status == SyncStatus.Failed)) Environment.ExitCode = 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed: {ex.Message}");
            Environment.ExitCode = 1;
        }
    }

    private static string ReadMasked(string prompt)
    {
        Console.Write(prompt);
        var sb = new System.Text.StringBuilder();
        while (Console.ReadKey(intercept: true) is var k && k.Key != ConsoleKey.Enter)
        {
            if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) sb.Length--; }
            else if (!char.IsControl(k.KeyChar)) sb.Append(k.KeyChar);
        }
        Console.WriteLine();
        return sb.ToString();
    }
}
