using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Portal;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Tests;

/// <summary>Pure rules of Module 2: the generation gate, FG rule, lifecycle table, identifiers and token. No database.</summary>
public class QrDecisionTests
{
    private static QrOrderGate Gate(bool cancelled = false, bool portal = true, AsBuiltStatus? lck = null, params (string fg, int id)[] approvals) =>
        new(1, cancelled, portal, lck is null ? null : 10, lck, approvals.ToDictionary(a => a.fg, a => a.id, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Locked_as_built_allows_generation()
    {
        var d = QrEligibilityService.Decide(Gate(lck: AsBuiltStatus.Locked), "FG-001", true);
        Assert.True(d.Allowed);
        Assert.Equal(ApprovalBasis.AsBuiltLocked, d.Basis);
        Assert.Equal(10, d.AsBuiltLockId);
    }

    [Theory]
    [InlineData(AsBuiltStatus.Open)]
    [InlineData(AsBuiltStatus.PendingApproval)]
    [InlineData(null)]
    public void Unlocked_as_built_without_approval_is_blocked(AsBuiltStatus? status)
    {
        var d = QrEligibilityService.Decide(Gate(lck: status), "FG-001", true);
        Assert.False(d.Allowed);
        Assert.Equal(QrBlockCodes.AsBuiltNotLocked, d.Code);
        Assert.Equal(ApprovalBasis.None, d.Basis);
    }

    [Fact]
    public void Special_approval_allows_generation_for_its_own_fg_only()
    {
        var gate = Gate(lck: AsBuiltStatus.Open, approvals: ("FG-001", 7));
        var ok = QrEligibilityService.Decide(gate, "fg-001", true);          // FG codes compare case-insensitively
        Assert.True(ok.Allowed);
        Assert.Equal(ApprovalBasis.SpecialApproval, ok.Basis);
        Assert.Equal(7, ok.SpecialApprovalId);
        Assert.False(QrEligibilityService.Decide(gate, "FG-002", true).Allowed);
    }

    [Fact]
    public void Locked_as_built_wins_over_a_special_approval() =>
        Assert.Equal(ApprovalBasis.AsBuiltLocked, QrEligibilityService.Decide(Gate(lck: AsBuiltStatus.Locked, approvals: ("FG-001", 7)), "FG-001", true).Basis);

    [Fact]
    public void Cancelled_order_and_non_portal_customer_block_before_anything_else()
    {
        Assert.Equal(QrBlockCodes.OrderCancelled, QrEligibilityService.Decide(Gate(cancelled: true, lck: AsBuiltStatus.Locked), "FG-001", true).Code);
        Assert.Equal(QrBlockCodes.NotPortalCustomer, QrEligibilityService.Decide(Gate(portal: false, lck: AsBuiltStatus.Locked), "FG-001", true).Code);
    }

    [Fact]
    public void Non_fg_item_is_blocked_even_when_locked() =>
        Assert.Equal(QrBlockCodes.NotFinishedGood, QrEligibilityService.Decide(Gate(lck: AsBuiltStatus.Locked), "CONS-1", false).Code);

    [Fact]
    public void Without_an_fg_rule_every_item_qualifies() => Assert.True(new QrOptions().IsFinishedGood("ANYTHING", null));

    [Fact]
    public void Fg_rule_by_group_or_prefix()
    {
        var o = new QrOptions { FgItemGroupNumbers = [105], FgItemCodePrefixes = ["FG"] };
        Assert.True(o.IsFinishedGood("X-1", 105));          // by group
        Assert.True(o.IsFinishedGood("fg-9", 3));           // by prefix, case-insensitive
        Assert.False(o.IsFinishedGood("X-1", 3));
        Assert.False(o.IsFinishedGood("X-1", null));
    }

    [Fact]
    public void Reason_floor_is_never_below_the_database_minimum() =>
        Assert.Equal(5, new QrOptions { ReasonMinLength = 1 }.EffectiveReasonMinLength);

    [Theory]
    [InlineData(PanelStatus.Generated, PanelStatus.Printed, true)]
    [InlineData(PanelStatus.Printed, PanelStatus.Dispatched, true)]
    [InlineData(PanelStatus.Generated, PanelStatus.Dispatched, false)]   // no skipping (Q10 assumption)
    [InlineData(PanelStatus.Printed, PanelStatus.Generated, false)]
    [InlineData(PanelStatus.Dispatched, PanelStatus.Printed, false)]
    [InlineData(PanelStatus.Dispatched, PanelStatus.Generated, false)]
    [InlineData(PanelStatus.Generated, PanelStatus.Voided, false)]       // Q9: no void flow
    public void Lifecycle_transition_table(PanelStatus from, PanelStatus to, bool allowed) =>
        Assert.Equal(allowed, QrLifecycleService.IsAllowed(from, to));

    [Fact]
    public void Identifiers_follow_the_agreed_format()
    {
        Assert.Equal("QR0000000042", QrIdentifiers.QrCode(42));
        Assert.Equal("FG-001-0001", QrIdentifiers.PanelCode("FG-001", 1));
        Assert.Equal("FG-001-0100", QrIdentifiers.PanelCode("FG-001", 100));
        Assert.Equal("FG-001-12345", QrIdentifiers.PanelCode("FG-001", 12345));   // grows past four digits
    }

    [Fact]
    public void Run_key_is_stable_for_the_same_request_and_differs_after_progress()
    {
        Assert.Equal(QrGenerationService.RunKey(5, QrRunTrigger.AsBuiltLocked, 10, 0), QrGenerationService.RunKey(5, QrRunTrigger.AsBuiltLocked, 10, 0));
        Assert.NotEqual(QrGenerationService.RunKey(5, QrRunTrigger.AsBuiltLocked, 10, 0), QrGenerationService.RunKey(5, QrRunTrigger.AsBuiltLocked, 10, 4));
    }

    private static QrTokenService Tokens(string baseUrl = "https://portal.example.com") => new(Options.Create(new QrOptions { PublicBaseUrl = baseUrl }));

    [Fact]
    public void Tokens_are_128_bit_hex_and_never_repeat()
    {
        var t = Tokens();
        var all = Enumerable.Range(0, 5000).Select(_ => t.Generate()).ToList();
        Assert.All(all, x => { Assert.Equal(32, x.Length); Assert.True(t.IsWellFormed(x)); });
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("short", false)]
    [InlineData("8F7X92KLM", true)]
    [InlineData("8F7X92KL-M", false)]
    [InlineData("../../etc/passwd", false)]
    public void Token_shape_check(string? token, bool ok) => Assert.Equal(ok, Tokens().IsWellFormed(token));

    [Fact]
    public void Qr_url_carries_only_the_token()
    {
        Assert.Equal("https://portal.example.com/qr/8F7X92KLM", Tokens("https://portal.example.com/").BuildUrl("8F7X92KLM"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://x.example.com")]
    [InlineData("https://x.example.com/?a=1")]
    public void Qr_url_needs_a_valid_public_base_url(string baseUrl) =>
        Assert.Throws<AppException>(() => Tokens(baseUrl).BuildUrl("8F7X92KLM"));
}
