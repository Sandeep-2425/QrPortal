/*
  Module 2 (automatic QR generation) schema integrity tests. Same rules as 001: one transaction, rolled back, each test
  states whether the statement must SUCCEED (OK) or be REJECTED (ERR). Needs migration 20261205064008_QrGenerationModule.
  Run:  sqlcmd -S <server> -d QRPortal -U <user> -C -I -i 002_qr_generation_integrity_tests.sql
*/
SET NOCOUNT ON;
DECLARE @r TABLE (n int IDENTITY, test nvarchar(200), expected varchar(3), got varchar(3));
DECLARE @got varchar(3), @h binary(32) = CAST(0 AS binary(32));
DECLARE @c1 int, @o1 int, @l1 int, @hd int, @hdl int, @p1 bigint, @p2 bigint, @da int, @dal int, @run bigint, @batch int, @seq1 bigint, @seq2 bigint;

BEGIN TRAN;

-- ---------- fixtures ----------
INSERT sap.Customer (CardCode, CardName, IsActive, SourceHash) VALUES ('T_C1', 'Tenant 1', 1, @h); SET @c1 = SCOPE_IDENTITY();
INSERT app.PrimaryCustomer (Id, DisplayName, IsPortalEnabled) VALUES (@c1, 'Tenant 1', 1);
INSERT sap.SalesOrder (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocTotal, DocumentStatus, IsCancelled, SourceHash)
  VALUES (900001, 100, '2026-01-01', @c1, 'T_C1', 'Tenant 1', 0, 'bost_Open', 0, @h); SET @o1 = SCOPE_IDENTITY();
INSERT sap.SalesOrderLine (SalesOrderId, LineNum, ItemCode, Quantity) VALUES (@o1, 0, 'T_FG1', 10); SET @l1 = SCOPE_IDENTITY();
INSERT app.QrHeader (PrimaryCustomerId, SourceType, SalesOrderId, SalesOrderLineId, FgCode, BatchCode, Status, PanelCount)
  VALUES (@c1, 'SalesOrder', @o1, @l1, 'T_FG1', 'T_B1', 'Generated', 2); SET @hd = SCOPE_IDENTITY();
INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, PanelCode, Status)
  VALUES (@hd, @c1, 1, 'QR9999999901', 'T_TOKEN_0000000001', 'T_FG1-0001', 'Generated'); SET @p1 = SCOPE_IDENTITY();
INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, PanelCode, Status)
  VALUES (@hd, @c1, 2, 'QR9999999902', 'T_TOKEN_0000000002', 'T_FG1-0002', 'Generated'); SET @p2 = SCOPE_IDENTITY();
INSERT app.DispatchAdvice (PrimaryCustomerId, AdviceNo, SalesOrderId, DispatchDate, Status) VALUES (@c1, 'T_DA1', @o1, '2026-01-05', 'Issued'); SET @da = SCOPE_IDENTITY();
INSERT app.DispatchAdviceLine (DispatchAdviceId, PrimaryCustomerId, SalesOrderLineId, Quantity) VALUES (@da, @c1, @l1, 2); SET @dal = SCOPE_IDENTITY();

-- ---------- batch shape: sales-order vs sales-order-less ----------
SET @got='OK'; BEGIN TRY INSERT app.QrHeader (PrimaryCustomerId, SourceType, SalesOrderId, SalesOrderLineId, FgCode, BatchCode, Status, PanelCount)
  VALUES (@c1, 'SalesOrderLess', NULL, NULL, 'T_FG1', 'T_B_SOLESS', 'Generated', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Sales-order-less batch (no order, no line) is allowed', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrHeader (PrimaryCustomerId, SourceType, SalesOrderId, SalesOrderLineId, FgCode, BatchCode, Status, PanelCount)
  VALUES (@c1, 'SalesOrderLess', @o1, @l1, 'T_FG1', 'T_B_BAD1', 'Generated', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Sales-order-less batch that names a sales order is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrHeader (PrimaryCustomerId, SourceType, SalesOrderId, SalesOrderLineId, FgCode, BatchCode, Status, PanelCount)
  VALUES (@c1, 'SalesOrder', NULL, NULL, 'T_FG1', 'T_B_BAD2', 'Generated', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Sales-order batch without order and line is rejected', 'ERR', @got);

-- ---------- identifiers ----------
SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, PanelCode, Status)
  VALUES (@hd, @c1, 3, 'QR9999999903', 'T_TOKEN_0000000003', 'T_FG1-0001', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate panel code is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, PanelCode, Status)
  VALUES (@hd, @c1, 3, 'QR9999999903', 'T_TOKEN_0000000001', 'T_FG1-0003', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate URL token is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, PanelCode, Status)
  VALUES (@hd, @c1, 3, 'QR9999999901', 'T_TOKEN_0000000003', 'T_FG1-0003', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate QR code id is rejected', 'ERR', @got);
SET @seq1 = NEXT VALUE FOR app.QrCodeNo; SET @seq2 = NEXT VALUE FOR app.QrCodeNo;
INSERT @r VALUES ('QR code sequence increases', 'OK', CASE WHEN @seq2 > @seq1 THEN 'OK' ELSE 'ERR' END);

-- ---------- generation runs ----------
SET @got='OK'; BEGIN TRY INSERT app.QrGenerationRun (RunKey, [Trigger], PrimaryCustomerId, SalesOrderId, SalesOrderLineId, FgCode, Basis, Status, RequestedPanels, CreatedPanels, SkippedExisting, StartedAtUtc)
  VALUES ('T_RUN1', 'AsBuiltLocked', @c1, @o1, @l1, 'T_FG1', 'AsBuiltLocked', 'Completed', 2, 2, 0, SYSUTCDATETIME()); SET @run = SCOPE_IDENTITY(); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Generation run is stored', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrGenerationRun (RunKey, [Trigger], PrimaryCustomerId, SalesOrderId, SalesOrderLineId, FgCode, Basis, Status, RequestedPanels, CreatedPanels, SkippedExisting, StartedAtUtc)
  VALUES ('T_RUN1', 'AsBuiltLocked', @c1, @o1, @l1, 'T_FG1', 'AsBuiltLocked', 'Completed', 2, 0, 2, SYSUTCDATETIME()); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Repeated run key (repeated request) is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrGenerationRun (RunKey, [Trigger], PrimaryCustomerId, FgCode, Basis, Status, RequestedPanels, CreatedPanels, SkippedExisting, StartedAtUtc)
  VALUES ('T_RUN2', 'SalesOrderLess', @c1, 'T_FG1', 'NotRequired', 'Completed', 1, 1, 0, SYSUTCDATETIME()); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Sales-order-less run without a reason is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrGenerationRun (RunKey, [Trigger], PrimaryCustomerId, FgCode, Basis, Status, RequestedPanels, CreatedPanels, SkippedExisting, Reason, StartedAtUtc)
  VALUES ('T_RUN3', 'SalesOrderLess', @c1, 'T_FG1', 'NotRequired', 'Completed', 1, 1, 0, 'Share test certificate with customer', SYSUTCDATETIME()); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Sales-order-less run with a reason is allowed', 'OK', @got);
SET @got='OK'; BEGIN TRY UPDATE app.QrPanel SET GenerationRunId = @run WHERE Id = @p1; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel can point to its generation run', 'OK', @got);

-- ---------- dispatch advice allocation ----------
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdvicePanel (PrimaryCustomerId, DispatchAdviceLineId, QrPanelId, LineSeq) VALUES (@c1, @dal, @p1, 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel allocated to a dispatch advice line', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdvicePanel (PrimaryCustomerId, DispatchAdviceLineId, QrPanelId, LineSeq) VALUES (@c1, @dal, @p1, 2); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Same panel on a second active allocation is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdvicePanel (PrimaryCustomerId, DispatchAdviceLineId, QrPanelId, LineSeq) VALUES (@c1, @dal, @p2, 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate line sequence on the same line is rejected', 'ERR', @got);
UPDATE app.DispatchAdvicePanel SET ReleasedAtUtc = SYSUTCDATETIME() WHERE QrPanelId = @p1;
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdvicePanel (PrimaryCustomerId, DispatchAdviceLineId, QrPanelId, LineSeq) VALUES (@c1, @dal, @p1, 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Released panel can be allocated again', 'OK', @got);

-- ---------- special approval ----------
SET @got='OK'; BEGIN TRY INSERT app.SpecialApproval (PrimaryCustomerId, SalesOrderId, FgCode, Reason, ApprovedByName, Status) VALUES (@c1, @o1, 'T_FG1', 'ok', 'T Manager', 'Active'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Special approval with a too-short reason is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.SpecialApproval (PrimaryCustomerId, SalesOrderId, FgCode, Reason, ApprovedByName, Status) VALUES (@c1, @o1, 'T_FG1', 'Customer needs panels early', 'T Manager', 'Active'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Special approval is stored', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.SpecialApproval (PrimaryCustomerId, SalesOrderId, FgCode, Reason, ApprovedByName, Status) VALUES (@c1, @o1, 'T_FG1', 'Second approval attempt', 'T Manager', 'Active'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Second active approval for the same order and FG is rejected', 'ERR', @got);

-- ---------- SAP event inbox, FG sequence, print batch ----------
SET @got='OK'; BEGIN TRY INSERT app.SapEventInbox (EventKey, ObjectType, DocEntry, Status, Attempts) VALUES ('T_EVT:1', 'DispatchAdvice', 1, 'Received', 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('SAP event is stored', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.SapEventInbox (EventKey, ObjectType, DocEntry, Status, Attempts) VALUES ('T_EVT:1', 'DispatchAdvice', 1, 'Received', 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Repeated SAP event key is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.FgPanelSequence (FgCode, LastNo) VALUES ('T_FG1', -1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Negative FG panel counter is rejected', 'ERR', @got);
INSERT app.FgPanelSequence (FgCode, LastNo) VALUES ('T_FG1', 2);
SET @got='OK'; BEGIN TRY INSERT app.FgPanelSequence (FgCode, LastNo) VALUES ('T_FG1', 3); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Second counter row for the same FG is rejected', 'ERR', @got);
INSERT app.QrPrintBatch (PrimaryCustomerId, BatchNo, Status) VALUES (@c1, 'T_PB1', 'Prepared'); SET @batch = SCOPE_IDENTITY();
INSERT app.QrPrintBatchItem (PrintBatchId, PrimaryCustomerId, QrPanelId, ItemNo, IsReprint) VALUES (@batch, @c1, @p1, 1, 0);
SET @got='OK'; BEGIN TRY INSERT app.QrPrintBatchItem (PrintBatchId, PrimaryCustomerId, QrPanelId, ItemNo, IsReprint) VALUES (@batch, @c1, @p1, 2, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Same panel twice in one print batch is rejected', 'ERR', @got);

-- ---------- append-only panel history ----------
SET @got='OK'; BEGIN TRY INSERT log.QrPanelHistory (QrPanelId, PrimaryCustomerId, Event, FromStatus, ToStatus, GenerationRunId, ActorKind, Note)
  VALUES (@p1, @c1, 'Generated', NULL, 'Generated', @run, 'System', 'T_history'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel history INSERT is allowed', 'OK', @got);
SET @got='OK'; BEGIN TRY UPDATE log.QrPanelHistory SET Note = 'tampered' WHERE Note = 'T_history'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel history UPDATE is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY DELETE log.QrPanelHistory WHERE Note = 'T_history'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel history DELETE is rejected', 'ERR', @got);

IF XACT_STATE() <> 0 ROLLBACK TRAN;

SELECT n AS [#], CASE WHEN expected = got THEN 'PASS' ELSE 'FAIL' END AS result, test FROM @r ORDER BY n;
SELECT SUM(CASE WHEN expected = got THEN 1 ELSE 0 END) AS passed, SUM(CASE WHEN expected <> got THEN 1 ELSE 0 END) AS failed FROM @r;
SELECT 'leftover test rows (must be 0)' AS [check], (SELECT COUNT(*) FROM sap.Customer WHERE CardCode LIKE 'T[_]C%') + (SELECT COUNT(*) FROM app.QrPanel WHERE QrCode LIKE 'QR99999999%') AS n;
