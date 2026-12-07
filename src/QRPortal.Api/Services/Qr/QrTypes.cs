using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Services.Qr;

/// <summary>Who caused a QR change: a signed-in user, or the system (automatic trigger, no fake user).</summary>
public sealed record QrActor(int? UserId, ActorKind Kind, string Name)
{
    public static QrActor System(string name = "system") => new(null, ActorKind.System, name);
    public static QrActor From(ICurrentUser user) => new(user.UserId, ActorKind.User, user.UserName ?? "unknown");
}

/// <summary>Facts about one sales order that decide whether QR codes may be generated for it.</summary>
public sealed record QrOrderGate(int SalesOrderId, bool Cancelled, bool PortalCustomer, int? AsBuiltLockId, AsBuiltStatus? AsBuiltStatus,
    IReadOnlyDictionary<string, int> ActiveApprovals);

public sealed record QrEligibility(bool Allowed, ApprovalBasis Basis, int? AsBuiltLockId, int? SpecialApprovalId, string? Code, string? Reason)
{
    public static QrEligibility Ok(ApprovalBasis basis, int? lockId, int? approvalId) => new(true, basis, lockId, approvalId, null, null);
    public static QrEligibility Blocked(string code, string reason) => new(false, ApprovalBasis.None, null, null, code, reason);
}

public static class QrBlockCodes
{
    public const string OrderCancelled = "OrderCancelled";
    public const string NotPortalCustomer = "NotPortalCustomer";
    public const string NotFinishedGood = "NotFinishedGood";
    public const string AsBuiltNotLocked = "AsBuiltNotLocked";
}

/// <summary>What happened to one panel in a lifecycle transition. Changed=false is an idempotent repeat.</summary>
public sealed record QrTransitionResult(long PanelId, string QrCode, PanelStatus From, PanelStatus To, bool Changed);

public sealed record QrTransitionContext(int? PrintBatchId = null, int? DispatchAdviceId = null, string? Note = null, bool IsReprint = false);

/// <summary>Builders for append-only history rows (the caller adds them to the context and saves in its own transaction).</summary>
public static class QrHistory
{
    public static QrPanelHistory Generated(QrPanel p, long runId, QrActor actor, string? note = null) => new()
    {
        QrPanelId = p.Id, PrimaryCustomerId = p.PrimaryCustomerId, Event = QrHistoryEvent.Generated, FromStatus = null, ToStatus = PanelStatus.Generated,
        GenerationRunId = runId, ActorUserId = actor.UserId, ActorKind = actor.Kind, OccurredAtUtc = DateTime.UtcNow, Note = Trim(note),
    };

    public static QrPanelHistory Transition(QrPanel p, QrHistoryEvent ev, PanelStatus? from, PanelStatus? to, QrActor actor, QrTransitionContext? ctx) => new()
    {
        QrPanelId = p.Id, PrimaryCustomerId = p.PrimaryCustomerId, Event = ev, FromStatus = from, ToStatus = to,
        PrintBatchId = ctx?.PrintBatchId, DispatchAdviceId = ctx?.DispatchAdviceId, ActorUserId = actor.UserId, ActorKind = actor.Kind,
        OccurredAtUtc = DateTime.UtcNow, Note = Trim(ctx?.Note),
    };

    private static string? Trim(string? s) => s is null ? null : s.Length > 500 ? s[..500] : s;
}
