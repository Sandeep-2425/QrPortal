BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN

    IF EXISTS (SELECT 1 FROM [app].[QrPanel] WHERE [PanelCode] IS NOT NULL GROUP BY [PanelCode] HAVING COUNT(*) > 1)
        THROW 50010, 'Cannot add the unique index on app.QrPanel.PanelCode: duplicate panel codes exist. Resolve them and run the migration again.', 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE SEQUENCE [app].[QrCodeNo] START WITH 1 INCREMENT BY 1 NO MINVALUE NO MAXVALUE NO CYCLE;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrPanel] ADD [GenerationRunId] bigint NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[app].[QrHeader]') AND [c].[name] = N'SalesOrderLineId');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [app].[QrHeader] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [app].[QrHeader] ALTER COLUMN [SalesOrderLineId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[app].[QrHeader]') AND [c].[name] = N'SalesOrderId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [app].[QrHeader] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [app].[QrHeader] ALTER COLUMN [SalesOrderId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrHeader] ADD [FgCode] nvarchar(50) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrHeader] ADD [ItemId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrHeader] ADD [SourceType] varchar(30) NOT NULL DEFAULT 'SalesOrder';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN

    UPDATE h SET h.[FgCode] = l.[ItemCode], h.[ItemId] = l.[ItemId]
    FROM [app].[QrHeader] h JOIN [sap].[SalesOrderLine] l ON l.[Id] = h.[SalesOrderLineId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[DispatchAdviceLine] ADD CONSTRAINT [AK_DispatchAdviceLine_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[DispatchAdvicePanel] (
        [Id] bigint NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [DispatchAdviceLineId] int NOT NULL,
        [QrPanelId] bigint NOT NULL,
        [LineSeq] int NOT NULL,
        [AllocatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [AllocatedByUserId] int NULL,
        [ReleasedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_DispatchAdvicePanel] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DispatchAdvicePanel_Seq] CHECK ([LineSeq] > 0),
        CONSTRAINT [FK_DispatchAdvicePanel_DispatchAdviceLine_DispatchAdviceLineId_PrimaryCustomerId] FOREIGN KEY ([DispatchAdviceLineId], [PrimaryCustomerId]) REFERENCES [app].[DispatchAdviceLine] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdvicePanel_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdvicePanel_QrPanel_QrPanelId_PrimaryCustomerId] FOREIGN KEY ([QrPanelId], [PrimaryCustomerId]) REFERENCES [app].[QrPanel] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdvicePanel_User_AllocatedByUserId] FOREIGN KEY ([AllocatedByUserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[FgPanelSequence] (
        [FgCode] nvarchar(50) NOT NULL,
        [LastNo] int NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_FgPanelSequence] PRIMARY KEY ([FgCode]),
        CONSTRAINT [CK_FgPanelSequence_LastNo] CHECK ([LastNo] >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[QrPrintBatch] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [BatchNo] nvarchar(30) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [Layout] nvarchar(100) NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_QrPrintBatch] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_QrPrintBatch_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [FK_QrPrintBatch_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[SapEventInbox] (
        [Id] bigint NOT NULL IDENTITY,
        [EventKey] nvarchar(100) NOT NULL,
        [ObjectType] varchar(30) NOT NULL,
        [DocEntry] int NOT NULL,
        [LineNum] int NULL,
        [PayloadHash] binary(32) NULL,
        [Status] varchar(30) NOT NULL,
        [Attempts] int NOT NULL,
        [NextAttemptAtUtc] datetime2 NULL,
        [LastError] nvarchar(2000) NULL,
        [ReceivedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ProcessedAtUtc] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SapEventInbox] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[SpecialApproval] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [SalesOrderId] int NOT NULL,
        [FgCode] nvarchar(50) NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [ApprovedByUserId] int NULL,
        [ApprovedByName] nvarchar(150) NOT NULL,
        [ApprovedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [Status] varchar(30) NOT NULL,
        [ClosedAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SpecialApproval] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SpecialApproval_Reason] CHECK (LEN(LTRIM(RTRIM([Reason]))) >= 5),
        CONSTRAINT [FK_SpecialApproval_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SpecialApproval_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SpecialApproval_User_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[QrPrintBatchItem] (
        [Id] bigint NOT NULL IDENTITY,
        [PrintBatchId] int NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [QrPanelId] bigint NOT NULL,
        [ItemNo] int NOT NULL,
        [IsReprint] bit NOT NULL,
        [PrintedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_QrPrintBatchItem] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QrPrintBatchItem_No] CHECK ([ItemNo] > 0),
        CONSTRAINT [FK_QrPrintBatchItem_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPrintBatchItem_QrPanel_QrPanelId_PrimaryCustomerId] FOREIGN KEY ([QrPanelId], [PrimaryCustomerId]) REFERENCES [app].[QrPanel] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPrintBatchItem_QrPrintBatch_PrintBatchId_PrimaryCustomerId] FOREIGN KEY ([PrintBatchId], [PrimaryCustomerId]) REFERENCES [app].[QrPrintBatch] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [app].[QrGenerationRun] (
        [Id] bigint NOT NULL IDENTITY,
        [RunKey] nvarchar(200) NOT NULL,
        [Trigger] varchar(30) NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [SalesOrderId] int NULL,
        [SalesOrderLineId] int NULL,
        [FgCode] nvarchar(50) NOT NULL,
        [Basis] varchar(30) NOT NULL,
        [SpecialApprovalId] int NULL,
        [AsBuiltLockId] int NULL,
        [Status] varchar(30) NOT NULL,
        [RequestedPanels] int NOT NULL,
        [CreatedPanels] int NOT NULL,
        [SkippedExisting] int NOT NULL,
        [Reason] nvarchar(500) NULL,
        [Error] nvarchar(2000) NULL,
        [CorrelationId] nvarchar(64) NULL,
        [StartedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CompletedAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_QrGenerationRun] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QrGenerationRun_Counts] CHECK ([RequestedPanels] >= 0 AND [CreatedPanels] >= 0 AND [SkippedExisting] >= 0),
        CONSTRAINT [CK_QrGenerationRun_SoLessReason] CHECK ([Trigger] <> 'SalesOrderLess' OR ([Reason] IS NOT NULL AND LEN(LTRIM(RTRIM([Reason]))) >= 5)),
        CONSTRAINT [FK_QrGenerationRun_AsBuiltLock_AsBuiltLockId] FOREIGN KEY ([AsBuiltLockId]) REFERENCES [app].[AsBuiltLock] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrGenerationRun_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrGenerationRun_SalesOrderLine_SalesOrderLineId_SalesOrderId] FOREIGN KEY ([SalesOrderLineId], [SalesOrderId]) REFERENCES [sap].[SalesOrderLine] ([Id], [SalesOrderId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrGenerationRun_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrGenerationRun_SpecialApproval_SpecialApprovalId] FOREIGN KEY ([SpecialApprovalId]) REFERENCES [app].[SpecialApproval] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE TABLE [log].[QrPanelHistory] (
        [Id] bigint NOT NULL IDENTITY,
        [QrPanelId] bigint NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [Event] varchar(30) NOT NULL,
        [FromStatus] varchar(30) NULL,
        [ToStatus] varchar(30) NULL,
        [GenerationRunId] bigint NULL,
        [PrintBatchId] int NULL,
        [DispatchAdviceId] int NULL,
        [ActorUserId] int NULL,
        [ActorKind] varchar(30) NOT NULL,
        [OccurredAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [Note] nvarchar(500) NULL,
        CONSTRAINT [PK_QrPanelHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QrPanelHistory_DispatchAdvice_DispatchAdviceId] FOREIGN KEY ([DispatchAdviceId]) REFERENCES [app].[DispatchAdvice] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPanelHistory_QrGenerationRun_GenerationRunId] FOREIGN KEY ([GenerationRunId]) REFERENCES [app].[QrGenerationRun] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPanelHistory_QrPanel_QrPanelId_PrimaryCustomerId] FOREIGN KEY ([QrPanelId], [PrimaryCustomerId]) REFERENCES [app].[QrPanel] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPanelHistory_QrPrintBatch_PrintBatchId] FOREIGN KEY ([PrintBatchId]) REFERENCES [app].[QrPrintBatch] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPanelHistory_User_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanel_GenerationRunId] ON [app].[QrPanel] ([GenerationRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_QrPanel_PanelCode] ON [app].[QrPanel] ([PanelCode]) WHERE [PanelCode] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrHeader_FgCode] ON [app].[QrHeader] ([FgCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrHeader_ItemId] ON [app].[QrHeader] ([ItemId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    EXEC(N'ALTER TABLE [app].[QrHeader] ADD CONSTRAINT [CK_QrHeader_SourceShape] CHECK (([SourceType] = ''SalesOrder'' AND [SalesOrderId] IS NOT NULL AND [SalesOrderLineId] IS NOT NULL) OR ([SourceType] = ''SalesOrderLess'' AND [SalesOrderId] IS NULL AND [SalesOrderLineId] IS NULL))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvicePanel_AllocatedByUserId] ON [app].[DispatchAdvicePanel] ([AllocatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvicePanel_DispatchAdviceLineId] ON [app].[DispatchAdvicePanel] ([DispatchAdviceLineId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvicePanel_DispatchAdviceLineId_PrimaryCustomerId] ON [app].[DispatchAdvicePanel] ([DispatchAdviceLineId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvicePanel_PrimaryCustomerId] ON [app].[DispatchAdvicePanel] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvicePanel_QrPanelId_PrimaryCustomerId] ON [app].[DispatchAdvicePanel] ([QrPanelId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_DispatchAdvicePanel_ActiveLineSeq] ON [app].[DispatchAdvicePanel] ([DispatchAdviceLineId], [LineSeq]) WHERE [ReleasedAtUtc] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_DispatchAdvicePanel_ActivePanel] ON [app].[DispatchAdvicePanel] ([QrPanelId]) WHERE [ReleasedAtUtc] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_AsBuiltLockId] ON [app].[QrGenerationRun] ([AsBuiltLockId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_PrimaryCustomerId_StartedAtUtc] ON [app].[QrGenerationRun] ([PrimaryCustomerId], [StartedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrGenerationRun_RunKey] ON [app].[QrGenerationRun] ([RunKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_SalesOrderId_PrimaryCustomerId] ON [app].[QrGenerationRun] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_SalesOrderId_SalesOrderLineId] ON [app].[QrGenerationRun] ([SalesOrderId], [SalesOrderLineId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_SalesOrderLineId_SalesOrderId] ON [app].[QrGenerationRun] ([SalesOrderLineId], [SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_SpecialApprovalId] ON [app].[QrGenerationRun] ([SpecialApprovalId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrGenerationRun_Status_StartedAtUtc] ON [app].[QrGenerationRun] ([Status], [StartedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_ActorUserId] ON [log].[QrPanelHistory] ([ActorUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_DispatchAdviceId] ON [log].[QrPanelHistory] ([DispatchAdviceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_GenerationRunId] ON [log].[QrPanelHistory] ([GenerationRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_PrintBatchId] ON [log].[QrPanelHistory] ([PrintBatchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_QrPanelId_OccurredAtUtc] ON [log].[QrPanelHistory] ([QrPanelId], [OccurredAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPanelHistory_QrPanelId_PrimaryCustomerId] ON [log].[QrPanelHistory] ([QrPanelId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPrintBatch_BatchNo] ON [app].[QrPrintBatch] ([BatchNo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPrintBatch_PrimaryCustomerId_Status] ON [app].[QrPrintBatch] ([PrimaryCustomerId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPrintBatchItem_PrimaryCustomerId] ON [app].[QrPrintBatchItem] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPrintBatchItem_PrintBatchId_ItemNo] ON [app].[QrPrintBatchItem] ([PrintBatchId], [ItemNo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPrintBatchItem_PrintBatchId_PrimaryCustomerId] ON [app].[QrPrintBatchItem] ([PrintBatchId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPrintBatchItem_PrintBatchId_QrPanelId] ON [app].[QrPrintBatchItem] ([PrintBatchId], [QrPanelId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPrintBatchItem_QrPanelId] ON [app].[QrPrintBatchItem] ([QrPanelId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_QrPrintBatchItem_QrPanelId_PrimaryCustomerId] ON [app].[QrPrintBatchItem] ([QrPanelId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SapEventInbox_EventKey] ON [app].[SapEventInbox] ([EventKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_SapEventInbox_Status_NextAttemptAtUtc] ON [app].[SapEventInbox] ([Status], [NextAttemptAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_SpecialApproval_ApprovedByUserId] ON [app].[SpecialApproval] ([ApprovedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_SpecialApproval_PrimaryCustomerId] ON [app].[SpecialApproval] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    CREATE INDEX [IX_SpecialApproval_SalesOrderId_PrimaryCustomerId] ON [app].[SpecialApproval] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_SpecialApproval_OneActive] ON [app].[SpecialApproval] ([SalesOrderId], [FgCode]) WHERE [Status] = ''Active''');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrHeader] ADD CONSTRAINT [FK_QrHeader_Item_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [sap].[Item] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    ALTER TABLE [app].[QrPanel] ADD CONSTRAINT [FK_QrPanel_QrGenerationRun_GenerationRunId] FOREIGN KEY ([GenerationRunId]) REFERENCES [app].[QrGenerationRun] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN

    INSERT INTO [app].[FgPanelSequence] ([FgCode], [LastNo])
    SELECT s.[FgCode], CASE WHEN MAX(s.[n]) > COUNT(*) THEN MAX(s.[n]) ELSE COUNT(*) END
    FROM (SELECT h.[FgCode],
                 CASE WHEN CHARINDEX('-', p.[PanelCode]) > 0
                      THEN ISNULL(TRY_CAST(RIGHT(p.[PanelCode], CHARINDEX('-', REVERSE(p.[PanelCode])) - 1) AS int), 0) ELSE 0 END AS [n]
          FROM [app].[QrPanel] p JOIN [app].[QrHeader] h ON h.[Id] = p.[QrHeaderId] WHERE h.[FgCode] <> '') s
    GROUP BY s.[FgCode];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN

    DECLARE @next bigint = (SELECT ISNULL(MAX(CAST(SUBSTRING([QrCode], 3, 10) AS bigint)), 0) + 1 FROM [app].[QrPanel]
                            WHERE [QrCode] LIKE 'QR[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]');
    DECLARE @sql nvarchar(200) = N'ALTER SEQUENCE [app].[QrCodeNo] RESTART WITH ' + CAST(@next AS nvarchar(20));
    EXEC sp_executesql @sql;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN

    CREATE TRIGGER [log].[TR_QrPanelHistory_AppendOnly] ON [log].[QrPanelHistory]
    AFTER UPDATE, DELETE AS
    BEGIN
        THROW 50002, 'log.QrPanelHistory is append-only: UPDATE and DELETE are not allowed.', 1;
    END
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205064008_QrGenerationModule'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205064008_QrGenerationModule', N'8.0.34');
END;
GO

COMMIT;
GO

