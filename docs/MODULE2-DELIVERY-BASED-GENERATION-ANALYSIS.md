# Module 2: delivery-based QR generation, technical analysis

Status: **analysis only, nothing implemented.** Read together with `MODULE2-QR-GENERATION-ARCHITECTURE.md`. This changes the *eligibility rule* of the
generation engine already built (Phases 1, 2, 4); the engine's safety mechanisms are reused.

## 1. What exists today (inspected)

| Area | Finding |
|---|---|
| Delivery mirror | Already there: `sap.DeliveryNote` / `sap.DeliveryNoteLine` with `DocEntry`, `DocNum`, `IsCancelled` (ODLN.CANCELED), `DocumentStatus`, and per line `BaseType`, `BaseEntry`, `BaseLine`, plus `SalesOrderLineId` resolved from those three (never from ItemCode). Unique `(DeliveryNoteId, LineNum)`. Imported by `SalesOrderImporter.ImportDeliveryNotesAsync` through `ISalesOrderSource` (read-only SQL adapter `SapB1SqlSource`, table names and database in configuration, so nothing assumes `INSIGHT_SLIM`). |
| Sync | Incremental by `UpdateDate/CreateDate` watermark, per-item sync log (`SapSyncRun`, items). Scheduler exists but `ScheduleMinutes` defaults to 0 (manual only). |
| Service Layer | Only an options class exists. **No Service Layer client is implemented**; the authorised, working method is the read-only SQL account. |
| Not mirrored | `RDR1.DelivrdQty` / `OpenQty` (only `LineStatus`), return documents (ORDN/RDN1), line-level change detection. |
| Generation | Panels = **whole ordered quantity** of the SO line (`QrGenerationService.Panels`), gated by as-built lock or special approval. This is exactly what the new brief forbids. |
| FG to panel mapping | **None exists.** No table, no as-built field holding a panel count. The FRD excerpt says one QR per panel, but its example (100 panels, `FG-001-0001..0100`) reads as 1 unit = 1 panel. Architecture doc question Q4 is still open. |
| As-built lock | Per **sales order** (`AsBuiltLock`), and **there is no endpoint or screen that locks it** (Q5), so the gate can currently only be opened by a special approval or seed data. |

## 2. How sales orders and deliveries connect

`DLN1.BaseType = 17` and `DLN1.BaseEntry = RDR1.DocEntry` and `DLN1.BaseLine = RDR1.LineNum`. Already implemented as `SalesOrderLineId`.
Deliveries with another BaseType, or none (direct deliveries), have no sales order line: they are recorded, shown as "not linked to a sales order" and
**never** generate (no guessing by ItemCode).

## 3. Delivered quantity

Authoritative figure is computed locally, per SO line:

`Delivered = SUM(DLN1.Quantity)` over delivery lines linked to the line whose header is not cancelled. `Open = Ordered - Delivered` (floored at 0).

SAP's own `RDR1.DelivrdQty` / `OpenQty` are mirrored **only to reconcile**: a mismatch is reported, never used to generate. SAP cancellation marks the original
(`CANCELED='Y'`) and creates a cancellation document (`'C'`); both are excluded from Delivered.

## 4. Partial and multiple deliveries

Generation moves from "per sales order line" to **"per delivery line"**. Each delivery line is entitled to `PanelsFor(delivery qty)` panels. For one delivery line:
`missing = entitled - active panels already linked to that delivery line`; only `missing` is created. So delivery 1 (10) creates 10; delivery 2 (20) creates 20 more;
delivery 3 (15) creates 15; re-syncing any of them creates 0. Panel numbers keep continuing per FG (existing gapless counter), and the existing per-line `sp_getapplock`,
`RunKey` and unique indexes apply, with the run key extended to `DLN:{deliveryLineId}:{target}:{activeBefore}`.
If a posted delivery line's quantity ever changes, the same difference logic adds panels for an increase; a decrease is **not** auto-deleted, it raises an exception for review.

## 5. FG code to panels (needs your decision)

The brief says not to assume 1 unit = 1 panel and not to invent a rule. The data to decide it is not in the database or the FRD text I have. Proposal:

* New table `app.FgPanelMapping(ItemCode, PanelsPerUnit, Source, EffectiveFrom, ...)`, maintained by an administrator (and later fed by the as-built drawing if that holds the count).
* `IPanelCountResolver` returns panels for `(FG, delivered quantity)`. **No mapping row = no generation**; the line shows "Awaiting panel mapping". Nothing defaults silently.
* If the business confirms "1 unit = 1 panel", that is simply `PanelsPerUnit = 1` for every FG, set explicitly (or one global default switch you turn on knowingly).

## 6. As-built gate

Unchanged rule, evaluated when a delivery is processed: locked as-built or active special approval, else the delivery line waits as **Awaiting As-Built Lock**.
When the lock (or approval) happens later, the existing `IQrAutoGeneration` triggers re-process all waiting delivery lines of that order. **Blocker:** the lock itself (Q5) must be built for the flow to work end to end.

## 7. Detection

SAP B1 SQL and Service Layer offer no push event that this project can use, so: **incremental polling** (enable the scheduler, e.g. every few minutes) plus a
**post-sync hook** that processes every delivery changed in that run, plus a **nightly reconciliation** that recomputes Delivered per open SO line and compares it with the
panels generated and with SAP's `DelivrdQty`. The hook is idempotent, so overlaps and restarts are safe. A Service Layer source can be added later behind the same interface.

## 8. Duplicate prevention and failure handling

Reuse Phase 2 guarantees: one transaction per delivery line, per-line applock, unique `QrCode`/`Token`/`PanelCode`, failed runs recorded and retried reusing the run row. New: panel carries
`DeliveryNoteLineId`, and a filtered unique index `(DeliveryNoteLineId, DeliverySequence)` makes a second panel for the same delivered unit impossible even if code is wrong.
Sync failures leave the delivery unprocessed (it is picked up next run); nothing is generated from a partially imported delivery (header and lines are imported in one transaction already).

## 9. Cancellation, change, return

* **Cancelled delivery:** panels linked to it are **invalidated** (`Voided`, reason, delivery reference, history row; never deleted). Generated: voided directly. Printed: voided and flagged "sticker printed, recall". Dispatched: not changed automatically, raised as an exception to resolve manually. Dispatch allocation must refuse invalidated panels (Phase 3 guard).
* **Updated delivery:** reconcile by line difference (section 4), no blind regeneration.
* **Deleted / vanished from SAP:** treated as a reconciliation finding for review, not silently voided.
* **Returns:** imported separately (ORDN/RDN1), shown as returned quantity, **never** counted as a new delivery. Whether returned panels are voided or reused is a business decision (open question C).

## 10. Database changes (smallest set)

1. `sap.SalesOrderLine`: add `DelivrdQty`, `OpenQty` (reconciliation only).
2. `app.FgPanelMapping` (new).
3. `app.QrPanel`: add `DeliveryNoteLineId` (FK), `DeliverySequence`, `InvalidatedAtUtc`, `InvalidatedReason`, `InvalidatedByDeliveryId`; filtered unique index above. SAP document numbers are reached by joins (not copied), so traceability needs no duplicated SAP data.
4. `app.QrGenerationRun`: add `DeliveryNoteLineId`; trigger value `DeliveryDetected`.
5. `sap.ReturnNote`, `sap.ReturnNoteLine` (later phase).
6. Reuse as is: `QrGenerationRun` and `QrPanelHistory` (generation log), `SapSyncRun` (sync log), `QrCode`, headers.

Existing QR rows generated under the old whole-quantity rule have no delivery link: they stay, are marked legacy, and are never touched automatically.

## 11. UI

Inside the existing order drawer and QR Generation Runs page (no new navigation): per line **Ordered, Delivered, Open, Eligible panels, Generated, Pending, Delivery no., Status**.
Statuses: Awaiting Delivery, Partially Delivered, Delivered, Awaiting Panel Mapping, Awaiting As-Built Lock, QR Pending, Partially Generated, QR Generated, Generation Failed, Invalidated.
Undelivered lines show "QR generation pending delivery" and are not selectable. The manual **Generate QR** button (admin and primary customer) is kept only as a fallback that generates the pending *delivered* panels; it can never act on undelivered quantity.

## 12. Tests (mapped to your list)

T1 100 ordered / 10 delivered; T2 10 then 20 delivered; T3 zero delivery; T4 three lines, two delivered; T5 same delivery synced twice; T6 cancel after generation; T7 as-built not locked; T8 several partial deliveries on one line. Plus: a delivery with no SO base, a mismatch with `DelivrdQty`, a parallel double run, and a failure midway then retry. All against the real-migration LocalDB fixture already used.

## 13. Implementation order

D1 schema + mapping + mirrored quantities, D2 delivery-based eligibility and generation, D3 detection/scheduler/reconciliation, D4 cancellation and invalidation, D5 UI, D6 returns. Tests are written with each step.

## 14. Questions that block or change the design

* **A (blocker):** what defines the number of panels per FG (1 per unit, a per-FG number, or the as-built drawing)?
* **B (blocker for the full flow):** how is the as-built locked (Q5), per order or per FG? Today it is per order and has no screen.
* **C:** returned panels: invalidate, keep, or reuse on re-delivery?
* **D:** deliveries not based on a sales order: ignore, or allow with an admin action?
* **E:** should the manual Generate QR button remain at all once automatic detection runs?
* **F:** scheduler interval, and whether SAP may allow a Service Layer account later.

## 15. Decisions and implementation status

**Decision (user):** 1 unit = 1 panel; the number of QR codes equals the delivered (closed) quantity. No mapping table is needed, so section 5 is replaced by this rule (`QrGenerationService.Panels`).

| Step | Status |
|---|---|
| D1 schema: `QrPanel.DeliveryNoteLineId / DeliverySequence / InvalidatedAtUtc / InvalidatedReason`, unique `(DeliveryNoteLineId, DeliverySequence)`, trigger `DeliveryDetected` | Done, migration `DeliveryBasedQr` (**not yet applied** to the dev database) |
| D2 delivery-based engine (`AllocatePending`, per delivery line, legacy panels never duplicated) | Done, tested |
| D3 detection: `IQrDeliveryProcessor` runs after every SAP import and via `POST api/qr-generation/runs/process-deliveries` (admin) | Done, tested. The scheduler is still off by default (`SalesOrderSource:ScheduleMinutes`) |
| D4 cancelled delivery: panels invalidated (Voided + reason + history), printed ones flagged for recall, dispatched ones counted for manual review | Done, tested |
| D5 drawer: Ordered, Delivered, Open, Delivery no., Eligible panels, Generated, Pending, Status | Done (not viewed in a browser) |
| D6 returns (ORDN/RDN1), `RDR1.DelivrdQty` reconciliation, modified-delivery decreases | Not started |
| As-built lock screen/endpoint (Q5) | Not started: until then only special approvals open the gate |
