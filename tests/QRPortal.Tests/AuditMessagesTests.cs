using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services;

namespace QRPortal.Tests;

/// <summary>The Details column of the audit / activity pages: plain-English messages, never raw JSON.
/// The JSON samples are the shapes AuditService stores (taken from the dev database).</summary>
public class AuditMessagesTests
{
    [Theory]
    [InlineData("bad password", "Incorrect password entered. Access denied.")]
    [InlineData("unknown user", "No account exists with this login ID. Access denied.")]
    [InlineData("inactive user", "This account is deactivated. Access denied.")]
    [InlineData("locked out", "This account is temporarily locked after too many failed attempts. Access denied.")]
    [InlineData("customer portal access disabled", "Portal access is disabled for this customer. Access denied.")]
    [InlineData("registration PendingApproval", "The registration is still waiting for approval. Access denied.")]
    [InlineData("registration Rejected", "The registration was not approved. Access denied.")]
    [InlineData("signed in through the PrimaryCustomer portal, which is not this account's portal",
        "Tried to sign in through the Primary Customer portal, which is not this account's portal. Access denied.")]
    public void Failed_sign_ins_say_why(string reason, string expected) =>
        Assert.Equal(expected, AuditMessages.Describe(AuditAction.LoginFailed, "User", null, $$"""{"reason":"{{reason}}"}"""));

    [Fact]
    public void Locked_after_a_wrong_password() =>
        Assert.StartsWith("Incorrect password entered. Access denied, and the account is now locked",
            AuditMessages.Describe(AuditAction.LoginFailed, "User", null, """{"reason":"bad password; account locked"}"""));

    [Fact]
    public void Unknown_reason_is_still_a_sentence() =>
        Assert.Equal("Sign-in failed (something new). Access denied.",
            AuditMessages.Describe(AuditAction.LoginFailed, "User", null, """{"reason":"something new"}"""));

    [Fact]
    public void Successful_sign_in() =>
        Assert.Equal("Signed in successfully.", AuditMessages.Describe(AuditAction.Login, "User", null, null));

    [Theory]
    [InlineData(AuditAction.Update, "User", null, """{"field":"password"}""", "Password changed.")]
    [InlineData(AuditAction.Update, "User", """{"IsActive":true}""", """{"IsActive":false}""", "User account deactivated.")]
    [InlineData(AuditAction.Update, "User", """{"IsActive":false}""", """{"IsActive":true}""", "User account activated.")]
    [InlineData(AuditAction.Approve, "User", """{"status":"PendingApproval"}""",
        """{"status":"Approved","UserName":"archit07","PrimaryCustomerId":59,"note":null}""", "Registration of “archit07” approved.")]
    [InlineData(AuditAction.Approve, "User", """{"status":"PendingApproval"}""",
        """{"status":"Approved","UserName":"sandy","secondaryCustomerId":3,"approverRole":"Primary Customer","note":"Known site"}""",
        "Registration of “sandy” approved. Note: Known site.")]
    [InlineData(AuditAction.Reject, "User", """{"status":"PendingApproval"}""",
        """{"status":"Rejected","UserName":"x1","approverRole":"Administrator","reason":"Unknown company."}""",
        "Registration of “x1” rejected. Reason: Unknown company.")]
    [InlineData(AuditAction.Create, "User", null,
        """{"selfRegistered":true,"portal":"Auditor","UserName":"ssandeep","Email":"a@b.c","Mobile":"1","CompanyName":null,"requestedPrimaryCustomerId":null,"status":"PendingApproval"}""",
        "New registration for the Auditor portal (login ID “ssandeep”). Waiting for approval.")]
    [InlineData(AuditAction.Create, "User", null,
        """{"selfRegistered":true,"portal":"PrimaryCustomer","UserName":"archit07","CompanyName":"Decathlon","status":"PendingApproval"}""",
        "New registration for the Primary Customer portal (login ID “archit07”, company “Decathlon”). Waiting for approval.")]
    [InlineData(AuditAction.Create, "User", null,
        """{"UserName":"sandy","Email":"a@b.c","Mobile":null,"UserType":"SecondaryCustomer","PrimaryCustomerId":59,"SecondaryCustomerId":3,"roles":["SecondaryCustomer"],"createdBy":"administrator"}""",
        "User account “sandy” created for the Secondary Customer portal.")]
    [InlineData(AuditAction.Create, "User", null,
        """{"UserName":"admin","UserType":"Internal","roles":["Administrator"],"createdBy":"bootstrap"}""",
        "User account “admin” created for the Administrator portal during the initial setup.")]
    [InlineData(AuditAction.Create, "User", null,
        """{"UserName":"staff1","UserType":"Internal","roles":["InternalUser"],"createdBy":"administrator"}""",
        "User account “staff1” created for internal staff (Internal User role).")]
    [InlineData(AuditAction.Create, "User", null,
        """{"UserName":"aud1","UserType":"Internal","roles":["Auditor"],"createdBy":"administrator"}""",
        "User account “aud1” created for the Auditor portal.")]
    [InlineData(AuditAction.Create, "PrimaryCustomer", null, """{"DisplayName":"DECATHLON SPORTS INDIA PVT LTD","fromRegistration":"archit07"}""",
        "Primary customer “DECATHLON SPORTS INDIA PVT LTD” added to the portal from the registration of “archit07”.")]
    [InlineData(AuditAction.Update, "PrimaryCustomer", """{"IsPortalEnabled":true}""", """{"Enabled":false}""", "Portal access disabled for this customer.")]
    [InlineData(AuditAction.Create, "SecondaryCustomer", null, """{"Name":"cocotier2","CanDownloadQr":true}""",
        "Secondary customer “cocotier2” created. QR code download allowed.")]
    [InlineData(AuditAction.Create, "SecondaryCustomer", null, """{"Name":"Acme","fromRegistration":"acme1","CanDownloadQr":false,"shipTos":["S1","S2"]}""",
        "Secondary customer “Acme” created from the registration of “acme1”. QR code download not allowed. Ship-to linked: S1, S2.")]
    [InlineData(AuditAction.Update, "SecondaryCustomer", null, """{"IsActive":false}""", "Secondary customer deactivated.")]
    [InlineData(AuditAction.Update, "SecondaryCustomer", null, """{"field":"password reset"}""", "Login password reset for this secondary customer.")]
    [InlineData(AuditAction.Update, "SecondaryCustomer",
        """{"Name":"Acme","ContactName":null,"Email":"a@x.com","Phone":"1","CanDownloadQr":true}""",
        """{"Name":"Acme Ltd","ContactName":"Ravi","Email":"a@x.com","Phone":"1","CanDownloadQr":false}""",
        "Changed name from “Acme” to “Acme Ltd”; contact name from (empty) to “Ravi”; QR code download from allowed to not allowed.")]
    [InlineData(AuditAction.Update, "SecondaryCustomer", """{"Name":"Acme"}""", """{"Name":"Acme"}""", "Details saved with no changes.")]
    [InlineData(AuditAction.Update, "SecondaryCustomerOrderAccess", null, """{"orders":[11,12]}""",
        "Order access updated: 2 sales orders shared with this secondary customer.")]
    [InlineData(AuditAction.Update, "SecondaryCustomerShipTo", null, """{"shipTos":["SHIP-1","SHIP-2"]}""", "Ship-to addresses now linked: SHIP-1, SHIP-2.")]
    [InlineData(AuditAction.Update, "SecondaryCustomerShipTo", null, """{"shipTos":[]}""", "All ship-to addresses unlinked from this secondary customer.")]
    [InlineData(AuditAction.Other, "SapSync", null, """{"mode":"Incremental"}""", "Incremental SAP synchronisation started.")]
    public void Each_kind_of_entry_reads_as_a_sentence(AuditAction action, string entity, string? oldJson, string newJson, string expected) =>
        Assert.Equal(expected, AuditMessages.Describe(action, entity, oldJson, newJson));

    [Fact]
    public void Qr_generation_names_the_order_lines_and_code_ranges()
    {
        var json = """
            {"salesOrder":102753,"generated":105,"lines":[
              {"LineNum":0,"ItemCode":"29509S1890","Generated":30,"qrCodes":"QR0000000001..QR0000000030"},
              {"LineNum":1,"ItemCode":"29510S3411","Generated":75,"qrCodes":"QR0000000031..QR0000000105"}]}
            """;
        Assert.Equal("Generated 105 QR codes for sales order 102753 - line 0 (29509S1890): 30 codes, QR0000000001 to QR0000000030; " +
                     "line 1 (29510S3411): 75 codes, QR0000000031 to QR0000000105.",
            AuditMessages.Describe(AuditAction.Create, "QrBatch", null, json));
    }

    [Fact]
    public void Long_qr_batches_show_three_lines_and_a_count()
    {
        var lines = string.Join(",", Enumerable.Range(0, 5).Select(i => $$"""{"LineNum":{{i}},"ItemCode":"I{{i}}","Generated":1,"qrCodes":"QR{{i}}..QR{{i}}"}"""));
        var msg = AuditMessages.Describe(AuditAction.Create, "QrBatch", null, $$"""{"salesOrder":7,"generated":5,"lines":[{{lines}}]}""");
        Assert.EndsWith("line 2 (I2): 1 code, QR2; and 2 more lines.", msg);
    }

    [Theory]
    [InlineData("""{"someFlag":true,"customerName":"Acme","ids":[1,2],"nested":{"a":1}}""", "Some flag: Yes; Customer name: Acme; Ids: 1, 2.")]
    [InlineData("""{"x":null}""", null)]
    public void Unknown_shapes_never_show_json(string json, string? expected)
    {
        var msg = AuditMessages.Describe(AuditAction.Delete, "SomethingNew", null, json);
        Assert.Equal(expected, msg);
        Assert.DoesNotContain("{", msg ?? "");
    }

    [Fact]
    public void Nothing_stored_is_nothing_to_say() =>
        Assert.Null(AuditMessages.Describe(AuditAction.Update, "SomethingNew", null, null));

    [Fact]
    public void Text_that_is_not_json_is_shown_as_it_is() =>
        Assert.Equal("free text", AuditMessages.Describe(AuditAction.Other, "X", null, "free text"));
}
