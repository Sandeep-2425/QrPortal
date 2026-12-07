IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    IF SCHEMA_ID(N'app') IS NULL EXEC(N'CREATE SCHEMA [app];');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    IF SCHEMA_ID(N'log') IS NULL EXEC(N'CREATE SCHEMA [log];');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    IF SCHEMA_ID(N'sap') IS NULL EXEC(N'CREATE SCHEMA [sap];');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [log].[AuditLog] (
        [Id] bigint NOT NULL IDENTITY,
        [OccurredAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UserId] int NULL,
        [UserName] nvarchar(100) NULL,
        [PrimaryCustomerId] int NULL,
        [Action] varchar(30) NOT NULL,
        [EntityName] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(64) NULL,
        [OldValues] nvarchar(max) NULL,
        [NewValues] nvarchar(max) NULL,
        [CorrelationId] nvarchar(64) NULL,
        [IpAddress] nvarchar(45) NULL,
        CONSTRAINT [PK_AuditLog] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[DocumentType] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_DocumentType] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[Role] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(50) NOT NULL,
        [Description] nvarchar(200) NULL,
        CONSTRAINT [PK_Role] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [log].[SapSyncRun] (
        [Id] bigint NOT NULL IDENTITY,
        [ObjectType] varchar(30) NOT NULL,
        [Mode] varchar(30) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [StartedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CompletedAtUtc] datetime2 NULL,
        [TriggeredBy] nvarchar(100) NULL,
        [WatermarkFrom] datetime2 NULL,
        [WatermarkTo] datetime2 NULL,
        [RecordsFetched] int NOT NULL,
        [RecordsInserted] int NOT NULL,
        [RecordsUpdated] int NOT NULL,
        [RecordsUnchanged] int NOT NULL,
        [RecordsFailed] int NOT NULL,
        [ErrorSummary] nvarchar(2000) NULL,
        CONSTRAINT [PK_SapSyncRun] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[Customer] (
        [Id] int NOT NULL IDENTITY,
        [CardCode] nvarchar(15) NOT NULL,
        [CardName] nvarchar(100) NOT NULL,
        [CardType] nvarchar(20) NULL,
        [EmailAddress] nvarchar(100) NULL,
        [Phone1] nvarchar(20) NULL,
        [IsActive] bit NOT NULL,
        [SyncedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSyncRunId] bigint NULL,
        [SourceHash] binary(32) NOT NULL,
        [SapUpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_Customer] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Customer_SapSyncRun_LastSyncRunId] FOREIGN KEY ([LastSyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[Item] (
        [Id] int NOT NULL IDENTITY,
        [ItemCode] nvarchar(50) NOT NULL,
        [ItemName] nvarchar(200) NOT NULL,
        [ItemsGroupCode] int NULL,
        [InventoryUom] nvarchar(20) NULL,
        [IsActive] bit NOT NULL,
        [SyncedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSyncRunId] bigint NULL,
        [SourceHash] binary(32) NOT NULL,
        [SapUpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_Item] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Item_SapSyncRun_LastSyncRunId] FOREIGN KEY ([LastSyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[ItemGroup] (
        [Id] int NOT NULL IDENTITY,
        [GroupNumber] int NOT NULL,
        [GroupName] nvarchar(100) NOT NULL,
        [SyncedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSyncRunId] bigint NULL,
        [SourceHash] binary(32) NOT NULL,
        [SapUpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_ItemGroup] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ItemGroup_SapSyncRun_LastSyncRunId] FOREIGN KEY ([LastSyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [log].[SapSyncItemLog] (
        [Id] bigint NOT NULL IDENTITY,
        [SyncRunId] bigint NOT NULL,
        [ObjectType] varchar(30) NOT NULL,
        [SapKey] nvarchar(50) NOT NULL,
        [Outcome] varchar(30) NOT NULL,
        [Message] nvarchar(2000) NULL,
        [LoggedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_SapSyncItemLog] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SapSyncItemLog_SapSyncRun_SyncRunId] FOREIGN KEY ([SyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[DeliveryNote] (
        [Id] int NOT NULL IDENTITY,
        [DocEntry] int NOT NULL,
        [DocNum] int NOT NULL,
        [Series] int NULL,
        [DocDate] date NOT NULL,
        [CustomerId] int NOT NULL,
        [CardCode] nvarchar(15) NOT NULL,
        [CardName] nvarchar(100) NOT NULL,
        [NumAtCard] nvarchar(100) NULL,
        [Project] nvarchar(40) NULL,
        [DocumentStatus] nvarchar(20) NOT NULL,
        [IsCancelled] bit NOT NULL,
        [Comments] nvarchar(500) NULL,
        [SyncedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSyncRunId] bigint NULL,
        [SourceHash] binary(32) NOT NULL,
        [SapUpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_DeliveryNote] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_DeliveryNote_Id_CustomerId] UNIQUE ([Id], [CustomerId]),
        CONSTRAINT [FK_DeliveryNote_Customer_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [sap].[Customer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DeliveryNote_SapSyncRun_LastSyncRunId] FOREIGN KEY ([LastSyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[PrimaryCustomer] (
        [Id] int NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [IsPortalEnabled] bit NOT NULL,
        [Notes] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PrimaryCustomer] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PrimaryCustomer_Customer_Id] FOREIGN KEY ([Id]) REFERENCES [sap].[Customer] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[SalesOrder] (
        [Id] int NOT NULL IDENTITY,
        [DocEntry] int NOT NULL,
        [DocNum] int NOT NULL,
        [Series] int NULL,
        [DocDate] date NOT NULL,
        [DocDueDate] date NULL,
        [CustomerId] int NOT NULL,
        [CardCode] nvarchar(15) NOT NULL,
        [CardName] nvarchar(100) NOT NULL,
        [NumAtCard] nvarchar(100) NULL,
        [Project] nvarchar(40) NULL,
        [DocCurrency] nvarchar(10) NULL,
        [DocTotal] decimal(19,6) NOT NULL,
        [DocumentStatus] nvarchar(20) NOT NULL,
        [IsCancelled] bit NOT NULL,
        [Comments] nvarchar(500) NULL,
        [SyncedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSyncRunId] bigint NULL,
        [SourceHash] binary(32) NOT NULL,
        [SapUpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_SalesOrder] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_SalesOrder_Id_CustomerId] UNIQUE ([Id], [CustomerId]),
        CONSTRAINT [FK_SalesOrder_Customer_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [sap].[Customer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SalesOrder_SapSyncRun_LastSyncRunId] FOREIGN KEY ([LastSyncRunId]) REFERENCES [log].[SapSyncRun] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[Document] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [DocumentTypeId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [IsDeleted] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Document] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Document_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [FK_Document_DocumentType_DocumentTypeId] FOREIGN KEY ([DocumentTypeId]) REFERENCES [app].[DocumentType] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Document_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[SecondaryCustomer] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [ContactName] nvarchar(200) NULL,
        [Email] nvarchar(256) NULL,
        [Phone] nvarchar(40) NULL,
        [CanDownloadQr] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SecondaryCustomer] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_SecondaryCustomer_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [FK_SecondaryCustomer_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[DispatchAdvice] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [AdviceNo] nvarchar(50) NOT NULL,
        [SalesOrderId] int NOT NULL,
        [DeliveryNoteId] int NULL,
        [DispatchDate] date NOT NULL,
        [VehicleNo] nvarchar(30) NULL,
        [TransporterName] nvarchar(200) NULL,
        [Status] varchar(30) NOT NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DispatchAdvice] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_DispatchAdvice_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [FK_DispatchAdvice_DeliveryNote_DeliveryNoteId_PrimaryCustomerId] FOREIGN KEY ([DeliveryNoteId], [PrimaryCustomerId]) REFERENCES [sap].[DeliveryNote] ([Id], [CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdvice_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdvice_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[SalesOrderLine] (
        [Id] int NOT NULL IDENTITY,
        [SalesOrderId] int NOT NULL,
        [LineNum] int NOT NULL,
        [ItemCode] nvarchar(50) NOT NULL,
        [ItemId] int NULL,
        [ItemDescription] nvarchar(200) NULL,
        [Quantity] decimal(19,6) NOT NULL,
        [UnitPrice] decimal(19,6) NULL,
        [LineTotal] decimal(19,6) NULL,
        [WarehouseCode] nvarchar(20) NULL,
        [UomCode] nvarchar(20) NULL,
        [LineStatus] nvarchar(20) NULL,
        [ShipDate] date NULL,
        CONSTRAINT [PK_SalesOrderLine] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_SalesOrderLine_Id_SalesOrderId] UNIQUE ([Id], [SalesOrderId]),
        CONSTRAINT [FK_SalesOrderLine_Item_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [sap].[Item] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SalesOrderLine_SalesOrder_SalesOrderId] FOREIGN KEY ([SalesOrderId]) REFERENCES [sap].[SalesOrder] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[DocumentVersion] (
        [Id] int NOT NULL IDENTITY,
        [DocumentId] int NOT NULL,
        [VersionNo] int NOT NULL,
        [FileName] nvarchar(260) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [FileSizeBytes] bigint NOT NULL,
        [StoragePath] nvarchar(500) NOT NULL,
        [Sha256] binary(32) NOT NULL,
        [IsCurrent] bit NOT NULL,
        [ChangeNote] nvarchar(500) NULL,
        [UploadedByUserId] int NULL,
        [UploadedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_DocumentVersion] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_DocumentVersion_Id_DocumentId] UNIQUE ([Id], [DocumentId]),
        CONSTRAINT [CK_DocumentVersion_No] CHECK ([VersionNo] > 0),
        CONSTRAINT [FK_DocumentVersion_Document_DocumentId] FOREIGN KEY ([DocumentId]) REFERENCES [app].[Document] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[SecondaryCustomerOrderAccess] (
        [SecondaryCustomerId] int NOT NULL,
        [SalesOrderId] int NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [GrantedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [GrantedByUserId] int NULL,
        CONSTRAINT [PK_SecondaryCustomerOrderAccess] PRIMARY KEY ([SecondaryCustomerId], [SalesOrderId]),
        CONSTRAINT [FK_SecondaryCustomerOrderAccess_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SecondaryCustomerOrderAccess_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SecondaryCustomerOrderAccess_SecondaryCustomer_SecondaryCustomerId_PrimaryCustomerId] FOREIGN KEY ([SecondaryCustomerId], [PrimaryCustomerId]) REFERENCES [app].[SecondaryCustomer] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[User] (
        [Id] int NOT NULL IDENTITY,
        [UserName] nvarchar(100) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [UserType] varchar(30) NOT NULL,
        [PrimaryCustomerId] int NULL,
        [SecondaryCustomerId] int NULL,
        [IsActive] bit NOT NULL,
        [FailedLoginCount] int NOT NULL,
        [LockoutEndUtc] datetime2 NULL,
        [LastLoginUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_User] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_User_TypeScope] CHECK (([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NOT NULL)),
        CONSTRAINT [FK_User_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_User_SecondaryCustomer_SecondaryCustomerId_PrimaryCustomerId] FOREIGN KEY ([SecondaryCustomerId], [PrimaryCustomerId]) REFERENCES [app].[SecondaryCustomer] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [sap].[DeliveryNoteLine] (
        [Id] int NOT NULL IDENTITY,
        [DeliveryNoteId] int NOT NULL,
        [LineNum] int NOT NULL,
        [ItemCode] nvarchar(50) NOT NULL,
        [ItemDescription] nvarchar(200) NULL,
        [Quantity] decimal(19,6) NOT NULL,
        [WarehouseCode] nvarchar(20) NULL,
        [BaseType] int NULL,
        [BaseEntry] int NULL,
        [BaseLine] int NULL,
        [SalesOrderLineId] int NULL,
        CONSTRAINT [PK_DeliveryNoteLine] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeliveryNoteLine_DeliveryNote_DeliveryNoteId] FOREIGN KEY ([DeliveryNoteId]) REFERENCES [sap].[DeliveryNote] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DeliveryNoteLine_SalesOrderLine_SalesOrderLineId] FOREIGN KEY ([SalesOrderLineId]) REFERENCES [sap].[SalesOrderLine] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[QrHeader] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [SalesOrderId] int NOT NULL,
        [SalesOrderLineId] int NOT NULL,
        [BatchCode] nvarchar(50) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [PanelCount] int NOT NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_QrHeader] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_QrHeader_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [CK_QrHeader_PanelCount] CHECK ([PanelCount] >= 0),
        CONSTRAINT [FK_QrHeader_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrHeader_SalesOrderLine_SalesOrderLineId_SalesOrderId] FOREIGN KEY ([SalesOrderLineId], [SalesOrderId]) REFERENCES [sap].[SalesOrderLine] ([Id], [SalesOrderId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrHeader_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[AsBuiltLock] (
        [Id] int NOT NULL IDENTITY,
        [SalesOrderId] int NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [Status] varchar(30) NOT NULL,
        [LockedByUserId] int NULL,
        [LockedAtUtc] datetime2 NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AsBuiltLock] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AsBuiltLock_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AsBuiltLock_SalesOrder_SalesOrderId_PrimaryCustomerId] FOREIGN KEY ([SalesOrderId], [PrimaryCustomerId]) REFERENCES [sap].[SalesOrder] ([Id], [CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AsBuiltLock_User_LockedByUserId] FOREIGN KEY ([LockedByUserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[UserRole] (
        [UserId] int NOT NULL,
        [RoleId] int NOT NULL,
        [AssignedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_UserRole] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_UserRole_Role_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [app].[Role] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRole_User_UserId] FOREIGN KEY ([UserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[QrPanel] (
        [Id] bigint NOT NULL IDENTITY,
        [QrHeaderId] int NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [SequenceNo] int NOT NULL,
        [QrCode] nvarchar(20) NOT NULL,
        [QrToken] nvarchar(64) NOT NULL,
        [PanelCode] nvarchar(100) NULL,
        [Status] varchar(30) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_QrPanel] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_QrPanel_Id_PrimaryCustomerId] UNIQUE ([Id], [PrimaryCustomerId]),
        CONSTRAINT [AK_QrPanel_Id_QrHeaderId] UNIQUE ([Id], [QrHeaderId]),
        CONSTRAINT [CK_QrPanel_Sequence] CHECK ([SequenceNo] > 0),
        CONSTRAINT [FK_QrPanel_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrPanel_QrHeader_QrHeaderId_PrimaryCustomerId] FOREIGN KEY ([QrHeaderId], [PrimaryCustomerId]) REFERENCES [app].[QrHeader] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[AsBuiltApproval] (
        [Id] int NOT NULL IDENTITY,
        [AsBuiltLockId] int NOT NULL,
        [SubmissionNo] int NOT NULL,
        [Level] int NOT NULL,
        [ApproverUserId] int NOT NULL,
        [Decision] varchar(30) NOT NULL,
        [DecidedAtUtc] datetime2 NULL,
        [Comments] nvarchar(1000) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_AsBuiltApproval] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AsBuiltApproval_Level] CHECK ([Level] > 0 AND [SubmissionNo] > 0),
        CONSTRAINT [FK_AsBuiltApproval_AsBuiltLock_AsBuiltLockId] FOREIGN KEY ([AsBuiltLockId]) REFERENCES [app].[AsBuiltLock] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AsBuiltApproval_User_ApproverUserId] FOREIGN KEY ([ApproverUserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[DispatchAdviceLine] (
        [Id] int NOT NULL IDENTITY,
        [DispatchAdviceId] int NOT NULL,
        [PrimaryCustomerId] int NOT NULL,
        [SalesOrderLineId] int NOT NULL,
        [QrPanelId] bigint NULL,
        [Quantity] decimal(19,6) NOT NULL,
        CONSTRAINT [PK_DispatchAdviceLine] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DispatchAdviceLine_Qty] CHECK ([Quantity] > 0),
        CONSTRAINT [FK_DispatchAdviceLine_DispatchAdvice_DispatchAdviceId_PrimaryCustomerId] FOREIGN KEY ([DispatchAdviceId], [PrimaryCustomerId]) REFERENCES [app].[DispatchAdvice] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdviceLine_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdviceLine_QrPanel_QrPanelId_PrimaryCustomerId] FOREIGN KEY ([QrPanelId], [PrimaryCustomerId]) REFERENCES [app].[QrPanel] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DispatchAdviceLine_SalesOrderLine_SalesOrderLineId] FOREIGN KEY ([SalesOrderLineId]) REFERENCES [sap].[SalesOrderLine] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [log].[DocumentAccessLog] (
        [Id] bigint NOT NULL IDENTITY,
        [AccessedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [DocumentId] int NOT NULL,
        [DocumentVersionId] int NULL,
        [PrimaryCustomerId] int NOT NULL,
        [UserId] int NULL,
        [QrPanelId] bigint NULL,
        [Action] varchar(30) NOT NULL,
        [Result] varchar(30) NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(512) NULL,
        CONSTRAINT [PK_DocumentAccessLog] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DocumentAccessLog_DocumentVersion_DocumentVersionId] FOREIGN KEY ([DocumentVersionId]) REFERENCES [app].[DocumentVersion] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentAccessLog_Document_DocumentId] FOREIGN KEY ([DocumentId]) REFERENCES [app].[Document] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentAccessLog_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentAccessLog_QrPanel_QrPanelId] FOREIGN KEY ([QrPanelId]) REFERENCES [app].[QrPanel] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentAccessLog_User_UserId] FOREIGN KEY ([UserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [app].[QrDocumentMap] (
        [Id] int NOT NULL IDENTITY,
        [PrimaryCustomerId] int NOT NULL,
        [QrHeaderId] int NOT NULL,
        [QrPanelId] bigint NULL,
        [DocumentId] int NOT NULL,
        [PinnedVersionId] int NULL,
        [IsVisibleToCustomer] bit NOT NULL,
        [SortOrder] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_QrDocumentMap] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QrDocumentMap_DocumentVersion_PinnedVersionId_DocumentId] FOREIGN KEY ([PinnedVersionId], [DocumentId]) REFERENCES [app].[DocumentVersion] ([Id], [DocumentId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrDocumentMap_Document_DocumentId_PrimaryCustomerId] FOREIGN KEY ([DocumentId], [PrimaryCustomerId]) REFERENCES [app].[Document] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrDocumentMap_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrDocumentMap_QrHeader_QrHeaderId_PrimaryCustomerId] FOREIGN KEY ([QrHeaderId], [PrimaryCustomerId]) REFERENCES [app].[QrHeader] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrDocumentMap_QrPanel_QrPanelId_PrimaryCustomerId] FOREIGN KEY ([QrPanelId], [PrimaryCustomerId]) REFERENCES [app].[QrPanel] ([Id], [PrimaryCustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrDocumentMap_QrPanel_QrPanelId_QrHeaderId] FOREIGN KEY ([QrPanelId], [QrHeaderId]) REFERENCES [app].[QrPanel] ([Id], [QrHeaderId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE TABLE [log].[QrScanLog] (
        [Id] bigint NOT NULL IDENTITY,
        [ScannedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [QrPanelId] bigint NULL,
        [PrimaryCustomerId] int NULL,
        [ScannedToken] nvarchar(100) NOT NULL,
        [UserId] int NULL,
        [Result] varchar(30) NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(512) NULL,
        CONSTRAINT [PK_QrScanLog] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QrScanLog_PrimaryCustomer_PrimaryCustomerId] FOREIGN KEY ([PrimaryCustomerId]) REFERENCES [app].[PrimaryCustomer] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrScanLog_QrPanel_QrPanelId] FOREIGN KEY ([QrPanelId]) REFERENCES [app].[QrPanel] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QrScanLog_User_UserId] FOREIGN KEY ([UserId]) REFERENCES [app].[User] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[app].[Role]'))
        SET IDENTITY_INSERT [app].[Role] ON;
    EXEC(N'INSERT INTO [app].[Role] ([Id], [Description], [Name])
    VALUES (1, N''Full administrative access'', N''Administrator''),
    (2, N''Internal staff'', N''InternalUser''),
    (3, N''Can approve as-built locks'', N''Approver''),
    (4, N''Primary or secondary customer user'', N''CustomerUser'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[app].[Role]'))
        SET IDENTITY_INSERT [app].[Role] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AsBuiltApproval_ApproverUserId_Decision] ON [app].[AsBuiltApproval] ([ApproverUserId], [Decision]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AsBuiltApproval_AsBuiltLockId_SubmissionNo_Level] ON [app].[AsBuiltApproval] ([AsBuiltLockId], [SubmissionNo], [Level]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AsBuiltLock_LockedByUserId] ON [app].[AsBuiltLock] ([LockedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AsBuiltLock_PrimaryCustomerId] ON [app].[AsBuiltLock] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AsBuiltLock_SalesOrderId] ON [app].[AsBuiltLock] ([SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AsBuiltLock_SalesOrderId_PrimaryCustomerId] ON [app].[AsBuiltLock] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLog_EntityName_EntityId] ON [log].[AuditLog] ([EntityName], [EntityId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLog_OccurredAtUtc] ON [log].[AuditLog] ([OccurredAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLog_PrimaryCustomerId_OccurredAtUtc] ON [log].[AuditLog] ([PrimaryCustomerId], [OccurredAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLog_UserId_OccurredAtUtc] ON [log].[AuditLog] ([UserId], [OccurredAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customer_CardCode] ON [sap].[Customer] ([CardCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Customer_LastSyncRunId] ON [sap].[Customer] ([LastSyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DeliveryNote_CustomerId_DocDate] ON [sap].[DeliveryNote] ([CustomerId], [DocDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DeliveryNote_DocEntry] ON [sap].[DeliveryNote] ([DocEntry]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DeliveryNote_DocNum] ON [sap].[DeliveryNote] ([DocNum]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DeliveryNote_LastSyncRunId] ON [sap].[DeliveryNote] ([LastSyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DeliveryNoteLine_BaseType_BaseEntry_BaseLine] ON [sap].[DeliveryNoteLine] ([BaseType], [BaseEntry], [BaseLine]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DeliveryNoteLine_DeliveryNoteId_LineNum] ON [sap].[DeliveryNoteLine] ([DeliveryNoteId], [LineNum]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DeliveryNoteLine_SalesOrderLineId] ON [sap].[DeliveryNoteLine] ([SalesOrderLineId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DispatchAdvice_AdviceNo] ON [app].[DispatchAdvice] ([AdviceNo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvice_DeliveryNoteId] ON [app].[DispatchAdvice] ([DeliveryNoteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvice_DeliveryNoteId_PrimaryCustomerId] ON [app].[DispatchAdvice] ([DeliveryNoteId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvice_PrimaryCustomerId_DispatchDate] ON [app].[DispatchAdvice] ([PrimaryCustomerId], [DispatchDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvice_SalesOrderId] ON [app].[DispatchAdvice] ([SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdvice_SalesOrderId_PrimaryCustomerId] ON [app].[DispatchAdvice] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdviceLine_DispatchAdviceId] ON [app].[DispatchAdviceLine] ([DispatchAdviceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdviceLine_DispatchAdviceId_PrimaryCustomerId] ON [app].[DispatchAdviceLine] ([DispatchAdviceId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DispatchAdviceLine_DispatchAdviceId_QrPanelId] ON [app].[DispatchAdviceLine] ([DispatchAdviceId], [QrPanelId]) WHERE [QrPanelId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdviceLine_PrimaryCustomerId] ON [app].[DispatchAdviceLine] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdviceLine_QrPanelId_PrimaryCustomerId] ON [app].[DispatchAdviceLine] ([QrPanelId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DispatchAdviceLine_SalesOrderLineId] ON [app].[DispatchAdviceLine] ([SalesOrderLineId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Document_DocumentTypeId] ON [app].[Document] ([DocumentTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Document_PrimaryCustomerId_DocumentTypeId] ON [app].[Document] ([PrimaryCustomerId], [DocumentTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DocumentAccessLog_DocumentId_AccessedAtUtc] ON [log].[DocumentAccessLog] ([DocumentId], [AccessedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DocumentAccessLog_DocumentVersionId] ON [log].[DocumentAccessLog] ([DocumentVersionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DocumentAccessLog_PrimaryCustomerId_AccessedAtUtc] ON [log].[DocumentAccessLog] ([PrimaryCustomerId], [AccessedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DocumentAccessLog_QrPanelId] ON [log].[DocumentAccessLog] ([QrPanelId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DocumentAccessLog_UserId_AccessedAtUtc] ON [log].[DocumentAccessLog] ([UserId], [AccessedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DocumentType_Name] ON [app].[DocumentType] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DocumentVersion_DocumentId_VersionNo] ON [app].[DocumentVersion] ([DocumentId], [VersionNo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_DocumentVersion_OneCurrent] ON [app].[DocumentVersion] ([DocumentId]) WHERE [IsCurrent] = 1');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Item_ItemCode] ON [sap].[Item] ([ItemCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Item_ItemsGroupCode] ON [sap].[Item] ([ItemsGroupCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Item_LastSyncRunId] ON [sap].[Item] ([LastSyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ItemGroup_GroupNumber] ON [sap].[ItemGroup] ([GroupNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_ItemGroup_LastSyncRunId] ON [sap].[ItemGroup] ([LastSyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_DocumentId] ON [app].[QrDocumentMap] ([DocumentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_DocumentId_PrimaryCustomerId] ON [app].[QrDocumentMap] ([DocumentId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_PinnedVersionId_DocumentId] ON [app].[QrDocumentMap] ([PinnedVersionId], [DocumentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_PrimaryCustomerId] ON [app].[QrDocumentMap] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_QrHeaderId_PrimaryCustomerId] ON [app].[QrDocumentMap] ([QrHeaderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrDocumentMap_QrHeaderId_QrPanelId_DocumentId] ON [app].[QrDocumentMap] ([QrHeaderId], [QrPanelId], [DocumentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_QrPanelId] ON [app].[QrDocumentMap] ([QrPanelId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_QrPanelId_PrimaryCustomerId] ON [app].[QrDocumentMap] ([QrPanelId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrDocumentMap_QrPanelId_QrHeaderId] ON [app].[QrDocumentMap] ([QrPanelId], [QrHeaderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrHeader_BatchCode] ON [app].[QrHeader] ([BatchCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrHeader_PrimaryCustomerId_SalesOrderId] ON [app].[QrHeader] ([PrimaryCustomerId], [SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrHeader_SalesOrderId_PrimaryCustomerId] ON [app].[QrHeader] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrHeader_SalesOrderLineId] ON [app].[QrHeader] ([SalesOrderLineId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrHeader_SalesOrderLineId_SalesOrderId] ON [app].[QrHeader] ([SalesOrderLineId], [SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrPanel_PrimaryCustomerId_Status] ON [app].[QrPanel] ([PrimaryCustomerId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPanel_QrCode] ON [app].[QrPanel] ([QrCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrPanel_QrHeaderId_PrimaryCustomerId] ON [app].[QrPanel] ([QrHeaderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPanel_QrHeaderId_SequenceNo] ON [app].[QrPanel] ([QrHeaderId], [SequenceNo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QrPanel_QrToken] ON [app].[QrPanel] ([QrToken]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrScanLog_PrimaryCustomerId_ScannedAtUtc] ON [log].[QrScanLog] ([PrimaryCustomerId], [ScannedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrScanLog_QrPanelId_ScannedAtUtc] ON [log].[QrScanLog] ([QrPanelId], [ScannedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrScanLog_ScannedAtUtc] ON [log].[QrScanLog] ([ScannedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_QrScanLog_UserId] ON [log].[QrScanLog] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Role_Name] ON [app].[Role] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrder_CustomerId_DocDate] ON [sap].[SalesOrder] ([CustomerId], [DocDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SalesOrder_DocEntry] ON [sap].[SalesOrder] ([DocEntry]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrder_DocNum] ON [sap].[SalesOrder] ([DocNum]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrder_LastSyncRunId] ON [sap].[SalesOrder] ([LastSyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrder_SapUpdatedAt] ON [sap].[SalesOrder] ([SapUpdatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrderLine_ItemCode] ON [sap].[SalesOrderLine] ([ItemCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SalesOrderLine_ItemId] ON [sap].[SalesOrderLine] ([ItemId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SalesOrderLine_SalesOrderId_LineNum] ON [sap].[SalesOrderLine] ([SalesOrderId], [LineNum]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SapSyncItemLog_ObjectType_SapKey] ON [log].[SapSyncItemLog] ([ObjectType], [SapKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SapSyncItemLog_SyncRunId] ON [log].[SapSyncItemLog] ([SyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SapSyncRun_ObjectType_StartedAtUtc] ON [log].[SapSyncRun] ([ObjectType], [StartedAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_SapSyncRun_OneRunningPerType] ON [log].[SapSyncRun] ([ObjectType]) WHERE [Status] = ''Running''');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SecondaryCustomer_PrimaryCustomerId_Name] ON [app].[SecondaryCustomer] ([PrimaryCustomerId], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SecondaryCustomerOrderAccess_PrimaryCustomerId] ON [app].[SecondaryCustomerOrderAccess] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SecondaryCustomerOrderAccess_SalesOrderId] ON [app].[SecondaryCustomerOrderAccess] ([SalesOrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SecondaryCustomerOrderAccess_SalesOrderId_PrimaryCustomerId] ON [app].[SecondaryCustomerOrderAccess] ([SalesOrderId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SecondaryCustomerOrderAccess_SecondaryCustomerId_PrimaryCustomerId] ON [app].[SecondaryCustomerOrderAccess] ([SecondaryCustomerId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_User_Email] ON [app].[User] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_User_PrimaryCustomerId] ON [app].[User] ([PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_User_SecondaryCustomerId_PrimaryCustomerId] ON [app].[User] ([SecondaryCustomerId], [PrimaryCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_User_UserName] ON [app].[User] ([UserName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_UserRole_RoleId] ON [app].[UserRole] ([RoleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN

    CREATE TRIGGER [log].[TR_AuditLog_AppendOnly] ON [log].[AuditLog]
    AFTER UPDATE, DELETE AS
    BEGIN
        THROW 50001, 'log.AuditLog is append-only: UPDATE and DELETE are not allowed.', 1;
    END
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203084751_InitialSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203084751_InitialSchema', N'8.0.34');
END;
GO

COMMIT;
GO

