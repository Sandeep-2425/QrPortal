using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace QRPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "app");

            migrationBuilder.EnsureSchema(
                name: "log");

            migrationBuilder.EnsureSchema(
                name: "sap");

            migrationBuilder.CreateTable(
                name: "AuditLog",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    EntityName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DocumentType",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Role",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Role", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SapSyncRun",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ObjectType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Mode = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TriggeredBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WatermarkFrom = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WatermarkTo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecordsFetched = table.Column<int>(type: "int", nullable: false),
                    RecordsInserted = table.Column<int>(type: "int", nullable: false),
                    RecordsUpdated = table.Column<int>(type: "int", nullable: false),
                    RecordsUnchanged = table.Column<int>(type: "int", nullable: false),
                    RecordsFailed = table.Column<int>(type: "int", nullable: false),
                    ErrorSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SapSyncRun", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Customer",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CardCode = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    CardName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CardType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    EmailAddress = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Phone1 = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSyncRunId = table.Column<long>(type: "bigint", nullable: true),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    SapUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Customer_SapSyncRun_LastSyncRunId",
                        column: x => x.LastSyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Item",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ItemsGroupCode = table.Column<int>(type: "int", nullable: true),
                    InventoryUom = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSyncRunId = table.Column<long>(type: "bigint", nullable: true),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    SapUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Item", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Item_SapSyncRun_LastSyncRunId",
                        column: x => x.LastSyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ItemGroup",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GroupNumber = table.Column<int>(type: "int", nullable: false),
                    GroupName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSyncRunId = table.Column<long>(type: "bigint", nullable: true),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    SapUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemGroup", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItemGroup_SapSyncRun_LastSyncRunId",
                        column: x => x.LastSyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SapSyncItemLog",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SyncRunId = table.Column<long>(type: "bigint", nullable: false),
                    ObjectType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    SapKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Outcome = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LoggedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SapSyncItemLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SapSyncItemLog_SapSyncRun_SyncRunId",
                        column: x => x.SyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryNote",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocEntry = table.Column<int>(type: "int", nullable: false),
                    DocNum = table.Column<int>(type: "int", nullable: false),
                    Series = table.Column<int>(type: "int", nullable: true),
                    DocDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CardCode = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    CardName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NumAtCard = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Project = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DocumentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                    Comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSyncRunId = table.Column<long>(type: "bigint", nullable: true),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    SapUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryNote", x => x.Id);
                    table.UniqueConstraint("AK_DeliveryNote_Id_CustomerId", x => new { x.Id, x.CustomerId });
                    table.ForeignKey(
                        name: "FK_DeliveryNote_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "sap",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryNote_SapSyncRun_LastSyncRunId",
                        column: x => x.LastSyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrimaryCustomer",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsPortalEnabled = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrimaryCustomer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrimaryCustomer_Customer_Id",
                        column: x => x.Id,
                        principalSchema: "sap",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrder",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocEntry = table.Column<int>(type: "int", nullable: false),
                    DocNum = table.Column<int>(type: "int", nullable: false),
                    Series = table.Column<int>(type: "int", nullable: true),
                    DocDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DocDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CardCode = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    CardName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NumAtCard = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Project = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DocCurrency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DocTotal = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    DocumentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                    Comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSyncRunId = table.Column<long>(type: "bigint", nullable: true),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    SapUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrder", x => x.Id);
                    table.UniqueConstraint("AK_SalesOrder_Id_CustomerId", x => new { x.Id, x.CustomerId });
                    table.ForeignKey(
                        name: "FK_SalesOrder_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "sap",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrder_SapSyncRun_LastSyncRunId",
                        column: x => x.LastSyncRunId,
                        principalSchema: "log",
                        principalTable: "SapSyncRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Document",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    DocumentTypeId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Document", x => x.Id);
                    table.UniqueConstraint("AK_Document_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.ForeignKey(
                        name: "FK_Document_DocumentType_DocumentTypeId",
                        column: x => x.DocumentTypeId,
                        principalSchema: "app",
                        principalTable: "DocumentType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Document_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecondaryCustomer",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    CanDownloadQr = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryCustomer", x => x.Id);
                    table.UniqueConstraint("AK_SecondaryCustomer_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.ForeignKey(
                        name: "FK_SecondaryCustomer_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DispatchAdvice",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    AdviceNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    DeliveryNoteId = table.Column<int>(type: "int", nullable: true),
                    DispatchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    VehicleNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    TransporterName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispatchAdvice", x => x.Id);
                    table.UniqueConstraint("AK_DispatchAdvice_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.ForeignKey(
                        name: "FK_DispatchAdvice_DeliveryNote_DeliveryNoteId_PrimaryCustomerId",
                        columns: x => new { x.DeliveryNoteId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "DeliveryNote",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdvice_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdvice_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLine",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    LineNum = table.Column<int>(type: "int", nullable: false),
                    ItemCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ItemId = table.Column<int>(type: "int", nullable: true),
                    ItemDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    LineTotal = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    WarehouseCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    UomCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    LineStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ShipDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLine", x => x.Id);
                    table.UniqueConstraint("AK_SalesOrderLine_Id_SalesOrderId", x => new { x.Id, x.SalesOrderId });
                    table.ForeignKey(
                        name: "FK_SalesOrderLine_Item_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "sap",
                        principalTable: "Item",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLine_SalesOrder_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentVersion",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocumentId = table.Column<int>(type: "int", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Sha256 = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                    ChangeNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UploadedByUserId = table.Column<int>(type: "int", nullable: true),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentVersion", x => x.Id);
                    table.UniqueConstraint("AK_DocumentVersion_Id_DocumentId", x => new { x.Id, x.DocumentId });
                    table.CheckConstraint("CK_DocumentVersion_No", "[VersionNo] > 0");
                    table.ForeignKey(
                        name: "FK_DocumentVersion_Document_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "app",
                        principalTable: "Document",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecondaryCustomerOrderAccess",
                schema: "app",
                columns: table => new
                {
                    SecondaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    GrantedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryCustomerOrderAccess", x => new { x.SecondaryCustomerId, x.SalesOrderId });
                    table.ForeignKey(
                        name: "FK_SecondaryCustomerOrderAccess_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecondaryCustomerOrderAccess_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecondaryCustomerOrderAccess_SecondaryCustomer_SecondaryCustomerId_PrimaryCustomerId",
                        columns: x => new { x.SecondaryCustomerId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "SecondaryCustomer",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "User",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UserType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: true),
                    SecondaryCustomerId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_User", x => x.Id);
                    table.CheckConstraint("CK_User_TypeScope", "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_User_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_User_SecondaryCustomer_SecondaryCustomerId_PrimaryCustomerId",
                        columns: x => new { x.SecondaryCustomerId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "SecondaryCustomer",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryNoteLine",
                schema: "sap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeliveryNoteId = table.Column<int>(type: "int", nullable: false),
                    LineNum = table.Column<int>(type: "int", nullable: false),
                    ItemCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ItemDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    WarehouseCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BaseType = table.Column<int>(type: "int", nullable: true),
                    BaseEntry = table.Column<int>(type: "int", nullable: true),
                    BaseLine = table.Column<int>(type: "int", nullable: true),
                    SalesOrderLineId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryNoteLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryNoteLine_DeliveryNote_DeliveryNoteId",
                        column: x => x.DeliveryNoteId,
                        principalSchema: "sap",
                        principalTable: "DeliveryNote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryNoteLine_SalesOrderLine_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalSchema: "sap",
                        principalTable: "SalesOrderLine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrHeader",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderLineId = table.Column<int>(type: "int", nullable: false),
                    BatchCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PanelCount = table.Column<int>(type: "int", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrHeader", x => x.Id);
                    table.UniqueConstraint("AK_QrHeader_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.CheckConstraint("CK_QrHeader_PanelCount", "[PanelCount] >= 0");
                    table.ForeignKey(
                        name: "FK_QrHeader_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrHeader_SalesOrderLine_SalesOrderLineId_SalesOrderId",
                        columns: x => new { x.SalesOrderLineId, x.SalesOrderId },
                        principalSchema: "sap",
                        principalTable: "SalesOrderLine",
                        principalColumns: new[] { "Id", "SalesOrderId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrHeader_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AsBuiltLock",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    LockedByUserId = table.Column<int>(type: "int", nullable: true),
                    LockedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsBuiltLock", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AsBuiltLock_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AsBuiltLock_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AsBuiltLock_User_LockedByUserId",
                        column: x => x.LockedByUserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserRole",
                schema: "app",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRole", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRole_Role_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "app",
                        principalTable: "Role",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRole_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrPanel",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QrHeaderId = table.Column<int>(type: "int", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SequenceNo = table.Column<int>(type: "int", nullable: false),
                    QrCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    QrToken = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PanelCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrPanel", x => x.Id);
                    table.UniqueConstraint("AK_QrPanel_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.UniqueConstraint("AK_QrPanel_Id_QrHeaderId", x => new { x.Id, x.QrHeaderId });
                    table.CheckConstraint("CK_QrPanel_Sequence", "[SequenceNo] > 0");
                    table.ForeignKey(
                        name: "FK_QrPanel_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPanel_QrHeader_QrHeaderId_PrimaryCustomerId",
                        columns: x => new { x.QrHeaderId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrHeader",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AsBuiltApproval",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AsBuiltLockId = table.Column<int>(type: "int", nullable: false),
                    SubmissionNo = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false),
                    ApproverUserId = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Comments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsBuiltApproval", x => x.Id);
                    table.CheckConstraint("CK_AsBuiltApproval_Level", "[Level] > 0 AND [SubmissionNo] > 0");
                    table.ForeignKey(
                        name: "FK_AsBuiltApproval_AsBuiltLock_AsBuiltLockId",
                        column: x => x.AsBuiltLockId,
                        principalSchema: "app",
                        principalTable: "AsBuiltLock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AsBuiltApproval_User_ApproverUserId",
                        column: x => x.ApproverUserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DispatchAdviceLine",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DispatchAdviceId = table.Column<int>(type: "int", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderLineId = table.Column<int>(type: "int", nullable: false),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispatchAdviceLine", x => x.Id);
                    table.CheckConstraint("CK_DispatchAdviceLine_Qty", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_DispatchAdviceLine_DispatchAdvice_DispatchAdviceId_PrimaryCustomerId",
                        columns: x => new { x.DispatchAdviceId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "DispatchAdvice",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdviceLine_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdviceLine_QrPanel_QrPanelId_PrimaryCustomerId",
                        columns: x => new { x.QrPanelId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdviceLine_SalesOrderLine_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalSchema: "sap",
                        principalTable: "SalesOrderLine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentAccessLog",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DocumentId = table.Column<int>(type: "int", nullable: false),
                    DocumentVersionId = table.Column<int>(type: "int", nullable: true),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: true),
                    Action = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Result = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentAccessLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentAccessLog_DocumentVersion_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalSchema: "app",
                        principalTable: "DocumentVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentAccessLog_Document_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "app",
                        principalTable: "Document",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentAccessLog_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentAccessLog_QrPanel_QrPanelId",
                        column: x => x.QrPanelId,
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentAccessLog_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrDocumentMap",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    QrHeaderId = table.Column<int>(type: "int", nullable: false),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: true),
                    DocumentId = table.Column<int>(type: "int", nullable: false),
                    PinnedVersionId = table.Column<int>(type: "int", nullable: true),
                    IsVisibleToCustomer = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrDocumentMap", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_DocumentVersion_PinnedVersionId_DocumentId",
                        columns: x => new { x.PinnedVersionId, x.DocumentId },
                        principalSchema: "app",
                        principalTable: "DocumentVersion",
                        principalColumns: new[] { "Id", "DocumentId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_Document_DocumentId_PrimaryCustomerId",
                        columns: x => new { x.DocumentId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "Document",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_QrHeader_QrHeaderId_PrimaryCustomerId",
                        columns: x => new { x.QrHeaderId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrHeader",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_QrPanel_QrPanelId_PrimaryCustomerId",
                        columns: x => new { x.QrPanelId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrDocumentMap_QrPanel_QrPanelId_QrHeaderId",
                        columns: x => new { x.QrPanelId, x.QrHeaderId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "QrHeaderId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrScanLog",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScannedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: true),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: true),
                    ScannedToken = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Result = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrScanLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrScanLog_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrScanLog_QrPanel_QrPanelId",
                        column: x => x.QrPanelId,
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrScanLog_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "app",
                table: "Role",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { 1, "Full administrative access", "Administrator" },
                    { 2, "Internal staff", "InternalUser" },
                    { 3, "Can approve as-built locks", "Approver" },
                    { 4, "Primary or secondary customer user", "CustomerUser" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltApproval_ApproverUserId_Decision",
                schema: "app",
                table: "AsBuiltApproval",
                columns: new[] { "ApproverUserId", "Decision" });

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltApproval_AsBuiltLockId_SubmissionNo_Level",
                schema: "app",
                table: "AsBuiltApproval",
                columns: new[] { "AsBuiltLockId", "SubmissionNo", "Level" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltLock_LockedByUserId",
                schema: "app",
                table: "AsBuiltLock",
                column: "LockedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltLock_PrimaryCustomerId",
                schema: "app",
                table: "AsBuiltLock",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltLock_SalesOrderId",
                schema: "app",
                table: "AsBuiltLock",
                column: "SalesOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AsBuiltLock_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "AsBuiltLock",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_EntityName_EntityId",
                schema: "log",
                table: "AuditLog",
                columns: new[] { "EntityName", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_OccurredAtUtc",
                schema: "log",
                table: "AuditLog",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_PrimaryCustomerId_OccurredAtUtc",
                schema: "log",
                table: "AuditLog",
                columns: new[] { "PrimaryCustomerId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_UserId_OccurredAtUtc",
                schema: "log",
                table: "AuditLog",
                columns: new[] { "UserId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Customer_CardCode",
                schema: "sap",
                table: "Customer",
                column: "CardCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customer_LastSyncRunId",
                schema: "sap",
                table: "Customer",
                column: "LastSyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNote_CustomerId_DocDate",
                schema: "sap",
                table: "DeliveryNote",
                columns: new[] { "CustomerId", "DocDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNote_DocEntry",
                schema: "sap",
                table: "DeliveryNote",
                column: "DocEntry",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNote_DocNum",
                schema: "sap",
                table: "DeliveryNote",
                column: "DocNum");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNote_LastSyncRunId",
                schema: "sap",
                table: "DeliveryNote",
                column: "LastSyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLine_BaseType_BaseEntry_BaseLine",
                schema: "sap",
                table: "DeliveryNoteLine",
                columns: new[] { "BaseType", "BaseEntry", "BaseLine" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLine_DeliveryNoteId_LineNum",
                schema: "sap",
                table: "DeliveryNoteLine",
                columns: new[] { "DeliveryNoteId", "LineNum" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLine_SalesOrderLineId",
                schema: "sap",
                table: "DeliveryNoteLine",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_AdviceNo",
                schema: "app",
                table: "DispatchAdvice",
                column: "AdviceNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_DeliveryNoteId",
                schema: "app",
                table: "DispatchAdvice",
                column: "DeliveryNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_DeliveryNoteId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdvice",
                columns: new[] { "DeliveryNoteId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_PrimaryCustomerId_DispatchDate",
                schema: "app",
                table: "DispatchAdvice",
                columns: new[] { "PrimaryCustomerId", "DispatchDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_SalesOrderId",
                schema: "app",
                table: "DispatchAdvice",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvice_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdvice",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_DispatchAdviceId",
                schema: "app",
                table: "DispatchAdviceLine",
                column: "DispatchAdviceId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_DispatchAdviceId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdviceLine",
                columns: new[] { "DispatchAdviceId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_DispatchAdviceId_QrPanelId",
                schema: "app",
                table: "DispatchAdviceLine",
                columns: new[] { "DispatchAdviceId", "QrPanelId" },
                unique: true,
                filter: "[QrPanelId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdviceLine",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_QrPanelId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdviceLine",
                columns: new[] { "QrPanelId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdviceLine_SalesOrderLineId",
                schema: "app",
                table: "DispatchAdviceLine",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_Document_DocumentTypeId",
                schema: "app",
                table: "Document",
                column: "DocumentTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Document_PrimaryCustomerId_DocumentTypeId",
                schema: "app",
                table: "Document",
                columns: new[] { "PrimaryCustomerId", "DocumentTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentAccessLog_DocumentId_AccessedAtUtc",
                schema: "log",
                table: "DocumentAccessLog",
                columns: new[] { "DocumentId", "AccessedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentAccessLog_DocumentVersionId",
                schema: "log",
                table: "DocumentAccessLog",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentAccessLog_PrimaryCustomerId_AccessedAtUtc",
                schema: "log",
                table: "DocumentAccessLog",
                columns: new[] { "PrimaryCustomerId", "AccessedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentAccessLog_QrPanelId",
                schema: "log",
                table: "DocumentAccessLog",
                column: "QrPanelId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentAccessLog_UserId_AccessedAtUtc",
                schema: "log",
                table: "DocumentAccessLog",
                columns: new[] { "UserId", "AccessedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentType_Name",
                schema: "app",
                table: "DocumentType",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentVersion_DocumentId_VersionNo",
                schema: "app",
                table: "DocumentVersion",
                columns: new[] { "DocumentId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_DocumentVersion_OneCurrent",
                schema: "app",
                table: "DocumentVersion",
                column: "DocumentId",
                unique: true,
                filter: "[IsCurrent] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Item_ItemCode",
                schema: "sap",
                table: "Item",
                column: "ItemCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Item_ItemsGroupCode",
                schema: "sap",
                table: "Item",
                column: "ItemsGroupCode");

            migrationBuilder.CreateIndex(
                name: "IX_Item_LastSyncRunId",
                schema: "sap",
                table: "Item",
                column: "LastSyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_ItemGroup_GroupNumber",
                schema: "sap",
                table: "ItemGroup",
                column: "GroupNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ItemGroup_LastSyncRunId",
                schema: "sap",
                table: "ItemGroup",
                column: "LastSyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_DocumentId",
                schema: "app",
                table: "QrDocumentMap",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_DocumentId_PrimaryCustomerId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "DocumentId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_PinnedVersionId_DocumentId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "PinnedVersionId", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_PrimaryCustomerId",
                schema: "app",
                table: "QrDocumentMap",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_QrHeaderId_PrimaryCustomerId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "QrHeaderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_QrHeaderId_QrPanelId_DocumentId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "QrHeaderId", "QrPanelId", "DocumentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_QrPanelId",
                schema: "app",
                table: "QrDocumentMap",
                column: "QrPanelId");

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_QrPanelId_PrimaryCustomerId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "QrPanelId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrDocumentMap_QrPanelId_QrHeaderId",
                schema: "app",
                table: "QrDocumentMap",
                columns: new[] { "QrPanelId", "QrHeaderId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_BatchCode",
                schema: "app",
                table: "QrHeader",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_PrimaryCustomerId_SalesOrderId",
                schema: "app",
                table: "QrHeader",
                columns: new[] { "PrimaryCustomerId", "SalesOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "QrHeader",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_SalesOrderLineId",
                schema: "app",
                table: "QrHeader",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_SalesOrderLineId_SalesOrderId",
                schema: "app",
                table: "QrHeader",
                columns: new[] { "SalesOrderLineId", "SalesOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_PrimaryCustomerId_Status",
                schema: "app",
                table: "QrPanel",
                columns: new[] { "PrimaryCustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_QrCode",
                schema: "app",
                table: "QrPanel",
                column: "QrCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_QrHeaderId_PrimaryCustomerId",
                schema: "app",
                table: "QrPanel",
                columns: new[] { "QrHeaderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_QrHeaderId_SequenceNo",
                schema: "app",
                table: "QrPanel",
                columns: new[] { "QrHeaderId", "SequenceNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_QrToken",
                schema: "app",
                table: "QrPanel",
                column: "QrToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrScanLog_PrimaryCustomerId_ScannedAtUtc",
                schema: "log",
                table: "QrScanLog",
                columns: new[] { "PrimaryCustomerId", "ScannedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QrScanLog_QrPanelId_ScannedAtUtc",
                schema: "log",
                table: "QrScanLog",
                columns: new[] { "QrPanelId", "ScannedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QrScanLog_ScannedAtUtc",
                schema: "log",
                table: "QrScanLog",
                column: "ScannedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_QrScanLog_UserId",
                schema: "log",
                table: "QrScanLog",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Role_Name",
                schema: "app",
                table: "Role",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_CustomerId_DocDate",
                schema: "sap",
                table: "SalesOrder",
                columns: new[] { "CustomerId", "DocDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_DocEntry",
                schema: "sap",
                table: "SalesOrder",
                column: "DocEntry",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_DocNum",
                schema: "sap",
                table: "SalesOrder",
                column: "DocNum");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_LastSyncRunId",
                schema: "sap",
                table: "SalesOrder",
                column: "LastSyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_SapUpdatedAt",
                schema: "sap",
                table: "SalesOrder",
                column: "SapUpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLine_ItemCode",
                schema: "sap",
                table: "SalesOrderLine",
                column: "ItemCode");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLine_ItemId",
                schema: "sap",
                table: "SalesOrderLine",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLine_SalesOrderId_LineNum",
                schema: "sap",
                table: "SalesOrderLine",
                columns: new[] { "SalesOrderId", "LineNum" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SapSyncItemLog_ObjectType_SapKey",
                schema: "log",
                table: "SapSyncItemLog",
                columns: new[] { "ObjectType", "SapKey" });

            migrationBuilder.CreateIndex(
                name: "IX_SapSyncItemLog_SyncRunId",
                schema: "log",
                table: "SapSyncItemLog",
                column: "SyncRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SapSyncRun_ObjectType_StartedAtUtc",
                schema: "log",
                table: "SapSyncRun",
                columns: new[] { "ObjectType", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_SapSyncRun_OneRunningPerType",
                schema: "log",
                table: "SapSyncRun",
                column: "ObjectType",
                unique: true,
                filter: "[Status] = 'Running'");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomer_PrimaryCustomerId_Name",
                schema: "app",
                table: "SecondaryCustomer",
                columns: new[] { "PrimaryCustomerId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerOrderAccess_PrimaryCustomerId",
                schema: "app",
                table: "SecondaryCustomerOrderAccess",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerOrderAccess_SalesOrderId",
                schema: "app",
                table: "SecondaryCustomerOrderAccess",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerOrderAccess_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "SecondaryCustomerOrderAccess",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerOrderAccess_SecondaryCustomerId_PrimaryCustomerId",
                schema: "app",
                table: "SecondaryCustomerOrderAccess",
                columns: new[] { "SecondaryCustomerId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_User_Email",
                schema: "app",
                table: "User",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_User_PrimaryCustomerId",
                schema: "app",
                table: "User",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_User_SecondaryCustomerId_PrimaryCustomerId",
                schema: "app",
                table: "User",
                columns: new[] { "SecondaryCustomerId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_User_UserName",
                schema: "app",
                table: "User",
                column: "UserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRole_RoleId",
                schema: "app",
                table: "UserRole",
                column: "RoleId");

            // Audit history must be tamper-evident: reject any UPDATE or DELETE on log.AuditLog.
            migrationBuilder.Sql(@"
CREATE TRIGGER [log].[TR_AuditLog_AppendOnly] ON [log].[AuditLog]
AFTER UPDATE, DELETE AS
BEGIN
    THROW 50001, 'log.AuditLog is append-only: UPDATE and DELETE are not allowed.', 1;
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER [log].[TR_AuditLog_AppendOnly]");

            migrationBuilder.DropTable(
                name: "AsBuiltApproval",
                schema: "app");

            migrationBuilder.DropTable(
                name: "AuditLog",
                schema: "log");

            migrationBuilder.DropTable(
                name: "DeliveryNoteLine",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "DispatchAdviceLine",
                schema: "app");

            migrationBuilder.DropTable(
                name: "DocumentAccessLog",
                schema: "log");

            migrationBuilder.DropTable(
                name: "ItemGroup",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "QrDocumentMap",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrScanLog",
                schema: "log");

            migrationBuilder.DropTable(
                name: "SapSyncItemLog",
                schema: "log");

            migrationBuilder.DropTable(
                name: "SecondaryCustomerOrderAccess",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserRole",
                schema: "app");

            migrationBuilder.DropTable(
                name: "AsBuiltLock",
                schema: "app");

            migrationBuilder.DropTable(
                name: "DispatchAdvice",
                schema: "app");

            migrationBuilder.DropTable(
                name: "DocumentVersion",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrPanel",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Role",
                schema: "app");

            migrationBuilder.DropTable(
                name: "User",
                schema: "app");

            migrationBuilder.DropTable(
                name: "DeliveryNote",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "Document",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrHeader",
                schema: "app");

            migrationBuilder.DropTable(
                name: "SecondaryCustomer",
                schema: "app");

            migrationBuilder.DropTable(
                name: "DocumentType",
                schema: "app");

            migrationBuilder.DropTable(
                name: "SalesOrderLine",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "PrimaryCustomer",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Item",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "SalesOrder",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "Customer",
                schema: "sap");

            migrationBuilder.DropTable(
                name: "SapSyncRun",
                schema: "log");
        }
    }
}
