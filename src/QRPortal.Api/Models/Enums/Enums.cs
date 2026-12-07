namespace QRPortal.Api.Models.Enums;

// All enums are persisted as readable strings (varchar(30)), see AppDbContext.ConfigureConventions.

public enum PortalUserType { Internal, PrimaryCustomer, SecondaryCustomer }
/// <summary>Approved = may sign in (every admin-created account). Self-registered accounts start as PendingApproval.</summary>
public enum RegistrationStatus { Approved, PendingApproval, Rejected }
public enum AsBuiltStatus { Open, PendingApproval, Locked }
public enum ApprovalDecision { Pending, Approved, Rejected }
public enum QrBatchStatus { Draft, Generated, Cancelled }
public enum PanelStatus { Generated, Printed, Dispatched, Voided }
public enum DispatchStatus { Draft, Issued, Cancelled }
public enum ScanResult { Valid, Invalid, Denied }
public enum DocumentAction { View, Download }
public enum AccessResult { Granted, Denied }
public enum AuditAction { Create, Update, Delete, Login, LoginFailed, Approve, Reject, Lock, Unlock, Other }
public enum SapObjectType { Customer, Item, ItemGroup, SalesOrder, DeliveryNote, DispatchAdvice }

// Module 2 - automatic QR generation (docs/MODULE2-QR-GENERATION-ARCHITECTURE.md)
public enum QrOrigin { SalesOrder, SalesOrderLess }
public enum QrRunTrigger { AsBuiltLocked, SpecialApproval, QuantityChange, AdminManual, AdminRetry, SalesOrderLess, CustomerRequest, DeliveryDetected }
public enum QrRunStatus { Started, Completed, Blocked, Failed }
/// <summary>Why generation was allowed: the as-built was locked, a special approval existed, or neither applies (sales-order-less).</summary>
public enum ApprovalBasis { None, AsBuiltLocked, SpecialApproval, NotRequired }   // None = blocked run, no basis found
public enum SpecialApprovalStatus { Active, ClosedByLock, Revoked }
public enum QrHistoryEvent { Generated, Allocated, Released, Printed, Reprinted, Dispatched, Voided, Note }
public enum ActorKind { User, System }
public enum InboxStatus { Received, Processing, Done, Blocked, Failed, Poison }
public enum PrintBatchStatus { Prepared, Printed, Cancelled }
public enum SyncMode { Full, Incremental }
public enum SyncStatus { Running, Succeeded, PartiallyFailed, Failed }
public enum SyncOutcome { Inserted, Updated, Unchanged, Failed }
