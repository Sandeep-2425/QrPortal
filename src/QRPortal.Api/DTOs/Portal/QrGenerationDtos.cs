namespace QRPortal.Api.DTOs.Portal;

// Module 2 - automatic QR generation API contracts.

/// <summary>One generation attempt (run log). Status: Started / Completed / Blocked / Failed.</summary>
public sealed record QrRunRow(long Id, DateTime StartedAtUtc, DateTime? CompletedAtUtc, string Trigger, string Status, string Basis, int? SalesOrderNo,
    int? SalesOrderId, int? SalesOrderLineId, string FgCode, string CustomerName, int RequestedPanels, int CreatedPanels, int SkippedExisting,
    string? Reason, string? Error, string? StartedBy);

public sealed record QrHistoryRow(long Id, DateTime OccurredAtUtc, string Event, string? FromStatus, string? ToStatus, string Actor, string? Note,
    long? GenerationRunId, int? PrintBatchId, int? DispatchAdviceId);

public sealed record SalesOrderLessQrRequest(int PrimaryCustomerId, string FgCode, int Quantity, string Reason, string ClientRequestId);

public sealed record SpecialApprovalRow(int Id, int SalesOrderId, int SalesOrderNo, string FgCode, string CustomerName, string Reason, string ApprovedBy,
    DateTime ApprovedAtUtc, string Status, DateTime? ClosedAtUtc);

public sealed record CreateSpecialApprovalRequest(int SalesOrderId, string FgCode, string Reason, string ApprovedBy);

/// <summary>Result of recording an approval: the approval, and what automatic generation did right after (or why it did nothing).</summary>
public sealed record SpecialApprovalResult(SpecialApprovalRow Approval, QrAutoGenerationOutcome Generation);

/// <summary>What an automatic trigger achieved. Generated=0 with a Message is normal (nothing to do, or still blocked), not an error.</summary>
public sealed record QrAutoGenerationOutcome(int Generated, string? Message, bool Failed);
