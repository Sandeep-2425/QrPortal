using QRPortal.Api.DTOs.Portal;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Services.Portal;

namespace QRPortal.Api.Services.Qr;

/// <summary>
/// The automatic triggers of FRD module 2: generation happens when the gate opens, not when someone presses a button.
/// Decision B: QR codes are generated as soon as the as-built is locked or a special approval is recorded, before any dispatch advice.
/// The caller (the lock or approval flow) has already saved its own change; whatever happens here must never undo it, so every
/// outcome is returned as data, never thrown. Wire <see cref="OnAsBuiltLockedAsync"/> into the as-built lock flow when that exists.
/// </summary>
public interface IQrAutoGeneration
{
    Task<QrAutoGenerationOutcome> OnAsBuiltLockedAsync(int salesOrderId, QrActor actor, CancellationToken ct);
    Task<QrAutoGenerationOutcome> OnSpecialApprovalAsync(int salesOrderId, string fgCode, QrActor actor, CancellationToken ct);
    /// <summary>New or still-ungenerated deliveries on this order: generates QR codes for the delivered quantity that has none yet.</summary>
    Task<QrAutoGenerationOutcome> OnDeliveryDetectedAsync(int salesOrderId, QrActor actor, CancellationToken ct);
}

public sealed class QrAutoGeneration(IQrGenerationService generation, ILogger<QrAutoGeneration> log) : IQrAutoGeneration
{
    public Task<QrAutoGenerationOutcome> OnAsBuiltLockedAsync(int salesOrderId, QrActor actor, CancellationToken ct) =>
        RunAsync(new QrGenerationRequest(salesOrderId, null, QrRunTrigger.AsBuiltLocked), actor, ct);

    public Task<QrAutoGenerationOutcome> OnSpecialApprovalAsync(int salesOrderId, string fgCode, QrActor actor, CancellationToken ct) =>
        RunAsync(new QrGenerationRequest(salesOrderId, null, QrRunTrigger.SpecialApproval, fgCode), actor, ct);

    public Task<QrAutoGenerationOutcome> OnDeliveryDetectedAsync(int salesOrderId, QrActor actor, CancellationToken ct) =>
        RunAsync(new QrGenerationRequest(salesOrderId, null, QrRunTrigger.DeliveryDetected), actor, ct);

    private async Task<QrAutoGenerationOutcome> RunAsync(QrGenerationRequest request, QrActor actor, CancellationToken ct)
    {
        try
        {
            var r = await generation.GenerateAsync(request, actor, ct);
            var failed = r.Failed ?? [];
            return new QrAutoGenerationOutcome(r.Generated,
                failed.Count > 0 ? "Some lines failed and can be retried: " + string.Join(" ", failed.Select(f => $"line {f.LineNum}: {f.Error}")) : null,
                failed.Count > 0);
        }
        catch (ConflictException ex)   // nothing to do / still blocked / order not eligible: normal, not a failure
        {
            return new QrAutoGenerationOutcome(0, ex.Message, false);
        }
        catch (AppException ex)
        {
            log.LogWarning(ex, "Automatic QR generation failed for sales order {Order} ({Trigger})", request.SalesOrderId, request.Trigger);
            return new QrAutoGenerationOutcome(0, ex.Message, true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Automatic QR generation crashed for sales order {Order} ({Trigger})", request.SalesOrderId, request.Trigger);
            return new QrAutoGenerationOutcome(0, "QR generation failed unexpectedly; see the generation run log and retry.", true);
        }
    }
}
