/*
  QRPortal schema integrity tests. Re-runnable: everything happens inside one transaction that is rolled
  back, so no data is left behind. Each test states whether the statement must SUCCEED (OK) or be REJECTED (ERR).
  Run:  sqlcmd -S <server> -d QRPortal -U <user> -C -i 001_integrity_tests.sql
*/
SET NOCOUNT ON;
DECLARE @r TABLE (n int IDENTITY, test nvarchar(200), expected varchar(3), got varchar(3));  -- table variable survives ROLLBACK
DECLARE @got varchar(3), @h binary(32) = CAST(0 AS binary(32));
DECLARE @c1 int, @c2 int, @o1 int, @o2 int, @l1 int, @l2 int, @h1 int, @h2 int, @p1 bigint, @p2 bigint,
        @sc1 int, @sc2 int, @doc1 int, @doc2 int, @dt int, @v1 int, @v2 int, @lockId int, @sr bigint;

BEGIN TRAN;

-- ---------- fixtures: two tenants, one order each, one line each ----------
INSERT sap.Customer (CardCode, CardName, IsActive, SourceHash) VALUES ('T_C1', 'Tenant 1', 1, @h); SET @c1 = SCOPE_IDENTITY();
INSERT sap.Customer (CardCode, CardName, IsActive, SourceHash) VALUES ('T_C2', 'Tenant 2', 1, @h); SET @c2 = SCOPE_IDENTITY();
INSERT app.PrimaryCustomer (Id, DisplayName, IsPortalEnabled) VALUES (@c1, 'Tenant 1', 1), (@c2, 'Tenant 2', 1);
INSERT sap.SalesOrder (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocTotal, DocumentStatus, IsCancelled, SourceHash)
  VALUES (900001, 100, '2026-01-01', @c1, 'T_C1', 'Tenant 1', 0, 'bost_Open', 0, @h); SET @o1 = SCOPE_IDENTITY();
INSERT sap.SalesOrder (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocTotal, DocumentStatus, IsCancelled, SourceHash)
  VALUES (900002, 101, '2026-01-01', @c2, 'T_C2', 'Tenant 2', 0, 'bost_Open', 0, @h); SET @o2 = SCOPE_IDENTITY();
INSERT sap.SalesOrderLine (SalesOrderId, LineNum, ItemCode, Quantity) VALUES (@o1, 0, 'ITEM1', 10); SET @l1 = SCOPE_IDENTITY();
INSERT sap.SalesOrderLine (SalesOrderId, LineNum, ItemCode, Quantity) VALUES (@o2, 0, 'ITEM1', 10); SET @l2 = SCOPE_IDENTITY();
INSERT app.SecondaryCustomer (PrimaryCustomerId, Name, CanDownloadQr, IsActive) VALUES (@c1, 'Sec of T1', 0, 1); SET @sc1 = SCOPE_IDENTITY();
INSERT app.SecondaryCustomer (PrimaryCustomerId, Name, CanDownloadQr, IsActive) VALUES (@c2, 'Sec of T2', 0, 1); SET @sc2 = SCOPE_IDENTITY();

-- ---------- SAP duplicate-sync protection ----------
SET @got='OK'; BEGIN TRY INSERT sap.SalesOrder (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocTotal, DocumentStatus, IsCancelled, SourceHash)
  VALUES (900001, 999, '2026-01-01', @c1, 'T_C1', 'x', 0, 'bost_Open', 0, @h); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate SAP DocEntry for sales order is rejected', 'ERR', @got);

SET @got='OK'; BEGIN TRY INSERT sap.Customer (CardCode, CardName, IsActive, SourceHash) VALUES ('T_C1', 'dup', 1, @h); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate CardCode is rejected', 'ERR', @got);

SET @got='OK'; BEGIN TRY INSERT sap.SalesOrderLine (SalesOrderId, LineNum, ItemCode, Quantity) VALUES (@o1, 0, 'ITEM2', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate LineNum within an order is rejected', 'ERR', @got);

SET @got='OK'; BEGIN TRY INSERT sap.DeliveryNote (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocumentStatus, IsCancelled, SourceHash)
  VALUES (800001, 1, '2026-01-02', @c1, 'T_C1', 'Tenant 1', 'bost_Open', 0, @h);
  INSERT sap.DeliveryNote (DocEntry, DocNum, DocDate, CustomerId, CardCode, CardName, DocumentStatus, IsCancelled, SourceHash)
  VALUES (800001, 2, '2026-01-02', @c1, 'T_C1', 'Tenant 1', 'bost_Open', 0, @h); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate SAP DocEntry for delivery note is rejected', 'ERR', @got);

-- ---------- sync-run concurrency ----------
INSERT log.SapSyncRun (ObjectType, Mode, Status, RecordsFetched, RecordsInserted, RecordsUpdated, RecordsUnchanged, RecordsFailed)
  VALUES ('SalesOrder', 'Incremental', 'Running', 0, 0, 0, 0, 0); SET @sr = SCOPE_IDENTITY();
SET @got='OK'; BEGIN TRY INSERT log.SapSyncRun (ObjectType, Mode, Status, RecordsFetched, RecordsInserted, RecordsUpdated, RecordsUnchanged, RecordsFailed)
  VALUES ('SalesOrder', 'Full', 'Running', 0, 0, 0, 0, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Second concurrent Running sync for same object type is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT log.SapSyncRun (ObjectType, Mode, Status, RecordsFetched, RecordsInserted, RecordsUpdated, RecordsUnchanged, RecordsFailed)
  VALUES ('Customer', 'Full', 'Running', 0, 0, 0, 0, 0);
  INSERT log.SapSyncRun (ObjectType, Mode, Status, RecordsFetched, RecordsInserted, RecordsUpdated, RecordsUnchanged, RecordsFailed)
  VALUES ('SalesOrder', 'Full', 'Succeeded', 0, 0, 0, 0, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Running sync of another type, and finished runs of same type, are allowed', 'OK', @got);

-- ---------- customer-wise data isolation ----------
SET @got='OK'; BEGIN TRY INSERT app.QrHeader (PrimaryCustomerId, SalesOrderId, SalesOrderLineId, BatchCode, Status, PanelCount)
  VALUES (@c2, @o1, @l1, 'B_BAD1', 'Draft', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('QR batch for tenant 2 on tenant 1''s order is rejected', 'ERR', @got);

SET @got='OK'; BEGIN TRY INSERT app.QrHeader (PrimaryCustomerId, SalesOrderId, SalesOrderLineId, BatchCode, Status, PanelCount)
  VALUES (@c1, @o1, @l2, 'B_BAD2', 'Draft', 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('QR batch whose line belongs to a different order is rejected', 'ERR', @got);

SET @got='OK'; BEGIN TRY
  INSERT app.QrHeader (PrimaryCustomerId, SalesOrderId, SalesOrderLineId, BatchCode, Status, PanelCount) VALUES (@c1, @o1, @l1, 'B_T1', 'Draft', 2); SET @h1 = SCOPE_IDENTITY();
  INSERT app.QrHeader (PrimaryCustomerId, SalesOrderId, SalesOrderLineId, BatchCode, Status, PanelCount) VALUES (@c2, @o2, @l2, 'B_T2', 'Draft', 2); SET @h2 = SCOPE_IDENTITY();
END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Valid QR batches for each tenant are accepted', 'OK', @got);

SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, Status) VALUES (@h1, @c2, 1, 'QBAD', 'tok_bad', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Panel tagged with another tenant than its batch is rejected', 'ERR', @got);

INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, Status) VALUES (@h1, @c1, 1, 'Q0001', 'tok_1', 'Generated'); SET @p1 = SCOPE_IDENTITY();
INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, Status) VALUES (@h2, @c2, 1, 'Q0002', 'tok_2', 'Generated'); SET @p2 = SCOPE_IDENTITY();
SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, Status) VALUES (@h1, @c1, 2, 'Q0003', 'tok_1', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate QR token is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrPanel (QrHeaderId, PrimaryCustomerId, SequenceNo, QrCode, QrToken, Status) VALUES (@h1, @c1, 1, 'Q0004', 'tok_4', 'Generated'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate panel sequence within a batch is rejected', 'ERR', @got);

-- ---------- users and roles ----------
SET @got='OK'; BEGIN TRY INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, PrimaryCustomerId, IsActive, FailedLoginCount)
  VALUES ('t_internal_bad', 't1@x.test', 'x', 'h', 'Internal', @c1, 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Internal user attached to a customer is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, PrimaryCustomerId, SecondaryCustomerId, IsActive, FailedLoginCount)
  VALUES ('t_sec_bad', 't2@x.test', 'x', 'h', 'SecondaryCustomer', @c1, @sc2, 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Secondary user whose secondary customer belongs to another tenant is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY
  INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, IsActive, FailedLoginCount) VALUES ('t_int', 't3@x.test', 'x', 'h', 'Internal', 1, 0);
  INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, PrimaryCustomerId, IsActive, FailedLoginCount) VALUES ('t_pri', 't4@x.test', 'x', 'h', 'PrimaryCustomer', @c1, 1, 0);
  INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, PrimaryCustomerId, SecondaryCustomerId, IsActive, FailedLoginCount) VALUES ('t_sec', 't5@x.test', 'x', 'h', 'SecondaryCustomer', @c1, @sc1, 1, 0);
END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Valid internal, primary and secondary users are accepted', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.[User] (UserName, Email, DisplayName, PasswordHash, UserType, IsActive, FailedLoginCount) VALUES ('t_int', 'other@x.test', 'x', 'h', 'Internal', 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate username is rejected', 'ERR', @got);
INSERT @r SELECT 'Starter roles are seeded (4)', 'OK', CASE WHEN (SELECT COUNT(*) FROM app.Role) = 4 THEN 'OK' ELSE 'ERR' END;

-- ---------- as-built lock ----------
SET @got='OK'; BEGIN TRY INSERT app.AsBuiltLock (SalesOrderId, PrimaryCustomerId, Status) VALUES (@o1, @c2, 'Open'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('As-built lock tagged with wrong tenant is rejected', 'ERR', @got);
INSERT app.AsBuiltLock (SalesOrderId, PrimaryCustomerId, Status) VALUES (@o1, @c1, 'Open'); SET @lockId = SCOPE_IDENTITY();
SET @got='OK'; BEGIN TRY INSERT app.AsBuiltLock (SalesOrderId, PrimaryCustomerId, Status) VALUES (@o1, @c1, 'Locked'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Second as-built lock for the same order is rejected', 'ERR', @got);

-- ---------- documents and versions ----------
INSERT app.DocumentType (Name, IsActive) VALUES ('T_Type', 1); SET @dt = SCOPE_IDENTITY();
INSERT app.Document (PrimaryCustomerId, DocumentTypeId, Title, IsDeleted) VALUES (@c1, @dt, 'Doc A', 0); SET @doc1 = SCOPE_IDENTITY();
INSERT app.Document (PrimaryCustomerId, DocumentTypeId, Title, IsDeleted) VALUES (@c2, @dt, 'Doc B', 0); SET @doc2 = SCOPE_IDENTITY();
INSERT app.DocumentVersion (DocumentId, VersionNo, FileName, ContentType, FileSizeBytes, StoragePath, Sha256, IsCurrent) VALUES (@doc1, 1, 'a.pdf', 'application/pdf', 1, 'p/a1', @h, 0); SET @v1 = SCOPE_IDENTITY();
INSERT app.DocumentVersion (DocumentId, VersionNo, FileName, ContentType, FileSizeBytes, StoragePath, Sha256, IsCurrent) VALUES (@doc1, 2, 'a.pdf', 'application/pdf', 1, 'p/a2', @h, 1);
INSERT app.DocumentVersion (DocumentId, VersionNo, FileName, ContentType, FileSizeBytes, StoragePath, Sha256, IsCurrent) VALUES (@doc2, 1, 'b.pdf', 'application/pdf', 1, 'p/b1', @h, 1); SET @v2 = SCOPE_IDENTITY();
SET @got='OK'; BEGIN TRY INSERT app.DocumentVersion (DocumentId, VersionNo, FileName, ContentType, FileSizeBytes, StoragePath, Sha256, IsCurrent) VALUES (@doc1, 3, 'a.pdf', 'application/pdf', 1, 'p/a3', @h, 1); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Two current versions of one document are rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.DocumentVersion (DocumentId, VersionNo, FileName, ContentType, FileSizeBytes, StoragePath, Sha256, IsCurrent) VALUES (@doc1, 2, 'a.pdf', 'application/pdf', 1, 'p/a2b', @h, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate version number is rejected', 'ERR', @got);

-- ---------- QR-document mapping ----------
SET @got='OK'; BEGIN TRY INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, NULL, @doc2, 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Mapping another tenant''s document to a QR batch is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, @p2, @doc1, 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Mapping a panel that belongs to another batch/tenant is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, PinnedVersionId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, NULL, @doc1, @v2, 1, 0); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Pinning a version of a different document is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY
  INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, PinnedVersionId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, NULL, @doc1, @v1, 1, 0);
  INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, @p1, @doc1, 1, 1);
END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Valid batch-wide and panel-level mappings are accepted', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.QrDocumentMap (PrimaryCustomerId, QrHeaderId, QrPanelId, DocumentId, IsVisibleToCustomer, SortOrder) VALUES (@c1, @h1, NULL, @doc1, 1, 2); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Duplicate batch-wide mapping (NULL panel) is rejected', 'ERR', @got);

-- ---------- dispatch ----------
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdvice (PrimaryCustomerId, AdviceNo, SalesOrderId, DispatchDate, Status) VALUES (@c2, 'DA_BAD', @o1, '2026-02-01', 'Draft'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Dispatch advice for another tenant''s order is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY
  INSERT app.DispatchAdvice (PrimaryCustomerId, AdviceNo, SalesOrderId, DispatchDate, Status) VALUES (@c1, 'DA_1', @o1, '2026-02-01', 'Draft');
  INSERT app.DispatchAdviceLine (DispatchAdviceId, PrimaryCustomerId, SalesOrderLineId, QrPanelId, Quantity) VALUES (SCOPE_IDENTITY(), @c1, @l1, @p1, 1);
END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Valid dispatch advice with a panel line is accepted', 'OK', @got);
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdviceLine (DispatchAdviceId, PrimaryCustomerId, SalesOrderLineId, QrPanelId, Quantity)
  SELECT TOP 1 Id, @c1, @l1, @p2, 1 FROM app.DispatchAdvice WHERE AdviceNo = 'DA_1'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Dispatch line referencing another tenant''s panel is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY INSERT app.DispatchAdviceLine (DispatchAdviceId, PrimaryCustomerId, SalesOrderLineId, QrPanelId, Quantity)
  SELECT TOP 1 Id, @c1, @l1, @p1, 0 FROM app.DispatchAdvice WHERE AdviceNo = 'DA_1'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Dispatch line with zero quantity is rejected', 'ERR', @got);

-- ---------- no cascading deletes ----------
SET @got='OK'; BEGIN TRY DELETE sap.SalesOrder WHERE Id = @o1; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Deleting an order that has dependants is rejected (no cascade)', 'ERR', @got);

-- ---------- audit log is append-only ----------
INSERT log.AuditLog (Action, EntityName, EntityId) VALUES ('Create', 'T_Entity', '1');
SET @got='OK'; BEGIN TRY INSERT log.AuditLog (Action, EntityName, EntityId, NewValues) VALUES ('Update', 'T_Entity', '1', '{}'); END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Audit log INSERT is allowed', 'OK', @got);
SET @got='OK'; BEGIN TRY UPDATE log.AuditLog SET EntityName = 'tampered' WHERE EntityName = 'T_Entity'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Audit log UPDATE is rejected', 'ERR', @got);
SET @got='OK'; BEGIN TRY DELETE log.AuditLog WHERE EntityName = 'T_Entity'; END TRY BEGIN CATCH SET @got='ERR'; END CATCH
INSERT @r VALUES ('Audit log DELETE is rejected', 'ERR', @got);

IF XACT_STATE() <> 0 ROLLBACK TRAN;

SELECT n AS [#], CASE WHEN expected = got THEN 'PASS' ELSE 'FAIL' END AS result, test FROM @r ORDER BY n;
SELECT SUM(CASE WHEN expected = got THEN 1 ELSE 0 END) AS passed, SUM(CASE WHEN expected <> got THEN 1 ELSE 0 END) AS failed FROM @r;
SELECT 'leftover test rows (must be 0)' AS [check], (SELECT COUNT(*) FROM sap.Customer WHERE CardCode LIKE 'T[_]C%') + (SELECT COUNT(*) FROM log.AuditLog WHERE EntityName LIKE 'T[_]%') AS n;
