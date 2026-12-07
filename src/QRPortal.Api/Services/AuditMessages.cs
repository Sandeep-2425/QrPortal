using System.Globalization;
using System.Text;
using System.Text.Json;
using QRPortal.Api.Models.Enums;

namespace QRPortal.Api.Services;

/// <summary>
/// Turns an audit entry (its action, entity and the JSON old / new values AuditService stores) into one plain-English
/// message for the Details column of the audit and activity pages, e.g. "Incorrect password entered. Access denied."
/// The stored JSON is not changed. A shape not known here still reads as "Label: value" pairs, never as raw JSON.
/// </summary>
public static class AuditMessages
{
    /// <summary>The message for one audit entry; null when there is nothing to say (the page shows "-").</summary>
    public static string? Describe(AuditAction action, string? entityName, string? oldJson, string? newJson)
    {
        using var oldDoc = Parse(oldJson);
        using var newDoc = Parse(newJson);
        if (newDoc is null && !string.IsNullOrWhiteSpace(newJson)) return newJson.Trim();   // not JSON: already text
        JsonElement? o = oldDoc?.RootElement, n = newDoc?.RootElement;

        var message = (action, entityName) switch
        {
            (AuditAction.Login, "User") => "Signed in successfully.",
            (AuditAction.LoginFailed, "User") => LoginFailure(Str(n, "reason")),
            (AuditAction.Create, "User") => UserCreated(n),
            (AuditAction.Update, "User") => UserUpdated(n),
            (AuditAction.Approve, "User") => Registration("approved", n, "note", "Note"),
            (AuditAction.Reject, "User") => Registration("rejected", n, "reason", "Reason"),
            (AuditAction.Create, "PrimaryCustomer") => PrimaryCreated(n),
            (AuditAction.Update, "PrimaryCustomer") => Bool(n, "Enabled") is { } on
                ? (on ? "Portal access enabled for this customer." : "Portal access disabled for this customer.") : null,
            (AuditAction.Create, "SecondaryCustomer") => SecondaryCreated(n),
            (AuditAction.Update, "SecondaryCustomer") => SecondaryUpdated(o, n),
            (AuditAction.Update, "SecondaryCustomerOrderAccess") => OrderAccess(n),
            (AuditAction.Update, "SecondaryCustomerShipTo") => ShipTos(n),
            (AuditAction.Create, "QrBatch") => QrBatch(n),
            (AuditAction.Other, "SapSync") => Str(n, "mode") is { } mode ? $"{mode} SAP synchronisation started." : "SAP synchronisation started.",
            _ => null
        };
        return message ?? Generic(n) ?? Generic(o);
    }

    /// <summary>Why a sign-in was refused, as the reason AuthService records it ("bad password", "unknown user", ...).</summary>
    public static string LoginFailure(string? reason)
    {
        var r = (reason ?? "").Trim();
        switch (r)
        {
            case "bad password": return "Incorrect password entered. Access denied.";
            case "bad password; account locked":
                return "Incorrect password entered. Access denied, and the account is now locked for a while after too many failed attempts.";
            case "unknown user": return "No account exists with this login ID. Access denied.";
            case "inactive user": return "This account is deactivated. Access denied.";
            case "locked out": return "This account is temporarily locked after too many failed attempts. Access denied.";
            case "customer portal access disabled": return "Portal access is disabled for this customer. Access denied.";
            case "": return "Sign-in failed. Access denied.";
        }
        if (r.StartsWith("registration ", StringComparison.Ordinal))
            return r["registration ".Length..] switch
            {
                nameof(RegistrationStatus.PendingApproval) => "The registration is still waiting for approval. Access denied.",
                nameof(RegistrationStatus.Rejected) => "The registration was not approved. Access denied.",
                var s => $"The registration is {Words(s).ToLowerInvariant()}. Access denied."
            };
        const string wrongPortal = "signed in through the ";
        if (r.StartsWith(wrongPortal, StringComparison.Ordinal) && r.IndexOf(" portal", wrongPortal.Length, StringComparison.Ordinal) is var end and > 0)
            return $"Tried to sign in through the {Words(r[wrongPortal.Length..end])} portal, which is not this account's portal. Access denied.";
        return $"Sign-in failed ({r}). Access denied.";
    }

    // ---------------- users and registrations ----------------

    private static string UserCreated(JsonElement? n)
    {
        var login = Quote(Str(n, "UserName"));
        if (Bool(n, "selfRegistered") == true)
        {
            var company = Str(n, "CompanyName") is { } c ? $", company {Quote(c)}" : "";
            var waiting = Str(n, "status") == nameof(RegistrationStatus.PendingApproval) ? " Waiting for approval." : "";
            return $"New registration for the {PortalLabel(Str(n, "portal"))} portal (login ID {login}{company}).{waiting}";
        }
        // the same portal PortalNames.For signs the account in to; other staff roles (InternalUser, Approver) have no portal of their own
        var roles = List(n, "roles");
        var target = Str(n, "UserType") switch
        {
            nameof(PortalUserType.PrimaryCustomer) or nameof(PortalUserType.SecondaryCustomer) => $"the {PortalLabel(Str(n, "UserType"))} portal",
            _ when roles.Contains("Administrator") => "the Administrator portal",
            _ when roles.Contains("Auditor") => "the Auditor portal",
            _ => roles.Count > 0 ? $"internal staff ({string.Join(", ", roles.Select(Words))} role)" : "internal staff"
        };
        var setup = Str(n, "createdBy") == "bootstrap" ? " during the initial setup" : "";
        return $"User account {login} created for {target}{setup}.";
    }

    private static string? UserUpdated(JsonElement? n)
    {
        if (Str(n, "field") == "password") return "Password changed.";
        if (Bool(n, "IsActive") is { } active) return active ? "User account activated." : "User account deactivated.";
        return null;
    }

    private static string Registration(string verb, JsonElement? n, string textKey, string textLabel)
    {
        var who = Str(n, "UserName") is { } u ? $"Registration of {Quote(u)} {verb}" : $"Registration {verb}";
        return who + "." + (Str(n, textKey) is { } t ? $" {textLabel}: {t}" + End(t) : "");
    }

    // ---------------- customers ----------------

    private static string PrimaryCreated(JsonElement? n)
    {
        var from = Str(n, "fromRegistration") is { } r ? $" from the registration of {Quote(r)}" : "";
        return $"Primary customer {Quote(Str(n, "DisplayName"))} added to the portal{from}.";
    }

    private static string SecondaryCreated(JsonElement? n)
    {
        var sb = new StringBuilder($"Secondary customer {Quote(Str(n, "Name"))} created");
        if (Str(n, "fromRegistration") is { } r) sb.Append($" from the registration of {Quote(r)}");
        sb.Append('.');
        if (Bool(n, "CanDownloadQr") is { } qr) sb.Append(qr ? " QR code download allowed." : " QR code download not allowed.");
        if (List(n, "shipTos") is { Count: > 0 } s) sb.Append($" Ship-to linked: {string.Join(", ", s)}.");
        return sb.ToString();
    }

    private static readonly (string Key, string Label)[] SecondaryFields =
        [("Name", "name"), ("ContactName", "contact name"), ("Email", "email"), ("Phone", "phone"), ("CanDownloadQr", "QR code download")];

    private static string? SecondaryUpdated(JsonElement? o, JsonElement? n)
    {
        if (Str(n, "field") == "password reset") return "Login password reset for this secondary customer.";
        if (o is null && Bool(n, "IsActive") is { } active) return active ? "Secondary customer activated." : "Secondary customer deactivated.";
        if (o is null || n is null) return null;
        var changes = new List<string>();
        foreach (var (key, label) in SecondaryFields)
        {
            var before = Value(Get(o, key)); var after = Value(Get(n, key));
            if (before != after) changes.Add($"{label} from {before} to {after}");
        }
        return changes.Count == 0 ? "Details saved with no changes." : "Changed " + string.Join("; ", changes) + ".";
    }

    private static string OrderAccess(JsonElement? n)
    {
        var count = Get(n, "orders") is { ValueKind: JsonValueKind.Array } a ? a.GetArrayLength() : 0;
        return count == 0 ? "Order access updated: no sales orders shared with this secondary customer."
            : $"Order access updated: {count} sales order{(count == 1 ? "" : "s")} shared with this secondary customer.";
    }

    private static string ShipTos(JsonElement? n) => List(n, "shipTos") is { Count: > 0 } s
        ? $"Ship-to addresses now linked: {string.Join(", ", s)}."
        : "All ship-to addresses unlinked from this secondary customer.";

    // ---------------- QR codes ----------------

    private const int QrLinesShown = 3;

    private static string QrBatch(JsonElement? n)
    {
        var total = Int(n, "generated") ?? 0;
        var sb = new StringBuilder($"Generated {total} QR code{(total == 1 ? "" : "s")}");
        if (Str(n, "salesOrder") is { } so) sb.Append($" for sales order {so}");
        var lines = Get(n, "lines") is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray().ToList() : new List<JsonElement>();
        var parts = lines.Take(QrLinesShown).Select(l =>
        {
            var count = Int(l, "Generated") ?? 0;
            var range = Str(l, "qrCodes")?.Split("..") is [var first, var last] ? (first == last ? first : $"{first} to {last}") : null;
            var item = Str(l, "ItemCode") is { } i ? $" ({i})" : "";
            return $"line {Str(l, "LineNum")}{item}: {count} code{(count == 1 ? "" : "s")}" + (range is null ? "" : ", " + range);
        }).ToList();
        if (lines.Count > QrLinesShown) parts.Add($"and {lines.Count - QrLinesShown} more line{(lines.Count - QrLinesShown == 1 ? "" : "s")}");
        if (parts.Count > 0) sb.Append(" - ").Append(string.Join("; ", parts));
        return sb.Append('.').ToString();
    }

    // ---------------- fallback: "Label: value; Label: value" ----------------

    private static string? Generic(JsonElement? e)
    {
        if (e is not { } v) return null;
        if (v.ValueKind != JsonValueKind.Object) return Scalar(v);
        var parts = new List<string>();
        foreach (var p in v.EnumerateObject())
            if (Scalar(p.Value) is { Length: > 0 } s) parts.Add($"{Capital(Words(p.Name))}: {s}");
        return parts.Count == 0 ? null : string.Join("; ", parts) + ".";
    }

    private static string? Scalar(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => v.GetString() is { Length: > 0 } s ? s.Trim() : null,
        JsonValueKind.Number => v.GetRawText(),
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Array => v.GetArrayLength() == 0 ? null
            : v.EnumerateArray().All(x => x.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                ? string.Join(", ", v.EnumerateArray().Select(x => Scalar(x)).Where(x => x is not null))
                : $"{v.GetArrayLength()} item{(v.GetArrayLength() == 1 ? "" : "s")}",
        _ => null
    };

    // ---------------- JSON helpers ----------------

    private static JsonDocument? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }

    private static JsonElement? Get(JsonElement? obj, string name)
    {
        if (obj is not { ValueKind: JsonValueKind.Object } o) return null;
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    private static string? Str(JsonElement? obj, string name) => Get(obj, name) is { } v ? v.ValueKind switch
    {
        JsonValueKind.String => v.GetString() is { } s && s.Trim().Length > 0 ? s.Trim() : null,
        JsonValueKind.Number => v.GetRawText(),
        _ => null
    } : null;

    private static bool? Bool(JsonElement? obj, string name) => Get(obj, name)?.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    private static int? Int(JsonElement? obj, string name) => Get(obj, name) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var i) ? i : null;

    private static List<string> List(JsonElement? obj, string name) => Get(obj, name) is { ValueKind: JsonValueKind.Array } a
        ? a.EnumerateArray().Select(x => Scalar(x)).Where(x => x is not null).Select(x => x!).ToList()
        : [];

    /// <summary>A field value for a "from ... to ..." change: quoted text, allowed / not allowed, or (empty).</summary>
    private static string Value(JsonElement? v) => v?.ValueKind switch
    {
        JsonValueKind.String when v.Value.GetString() is { } s && s.Trim().Length > 0 => Quote(s.Trim()),
        JsonValueKind.True => "allowed",
        JsonValueKind.False => "not allowed",
        JsonValueKind.Number => v.Value.GetRawText(),
        _ => "(empty)"
    };

    // ---------------- text helpers ----------------

    private static string Quote(string? s) => string.IsNullOrWhiteSpace(s) ? "(unnamed)" : "“" + s.Trim() + "”";

    private static string End(string s) => s.TrimEnd().EndsWith('.') || s.TrimEnd().EndsWith('!') || s.TrimEnd().EndsWith('?') ? "" : ".";

    private static string PortalLabel(string? portal) => string.IsNullOrWhiteSpace(portal) ? "customer" : Words(portal);

    /// <summary>"PrimaryCustomer" → "Primary Customer", "fromRegistration" → "from Registration", "IsActive" → "Is Active".</summary>
    private static string Words(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        for (var i = 0; i < s.Length; i++)
        {
            if (i > 0 && char.IsUpper(s[i]) && (char.IsLower(s[i - 1]) || i + 1 < s.Length && char.IsLower(s[i + 1]) && char.IsUpper(s[i - 1])))
                sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    private static string Capital(string s) =>
        s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..].ToLower(CultureInfo.InvariantCulture);
}
