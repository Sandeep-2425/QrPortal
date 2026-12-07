using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class QrGenerationModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fail early, with a clear message, if existing data would break the new unique index on PanelCode.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM [app].[QrPanel] WHERE [PanelCode] IS NOT NULL GROUP BY [PanelCode] HAVING COUNT(*) > 1)
    THROW 50010, 'Cannot add the unique index on app.QrPanel.PanelCode: duplicate panel codes exist. Resolve them and run the migration again.', 1;");

            migrationBuilder.CreateSequence(
                name: "QrCodeNo",
                schema: "app");

            migrationBuilder.AddColumn<long>(
                name: "GenerationRunId",
                schema: "app",
                table: "QrPanel",
                type: "bigint",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SalesOrderLineId",
                schema: "app",
                table: "QrHeader",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "SalesOrderId",
                schema: "app",
                table: "QrHeader",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "FgCode",
                schema: "app",
                table: "QrHeader",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ItemId",
                schema: "app",
                table: "QrHeader",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceType",
                schema: "app",
                table: "QrHeader",
                type: "varchar(30)",
                unicode: false,
                maxLength: 30,
                nullable: false,
                defaultValue: "SalesOrder");   // every existing batch belongs to a sales-order line

            // Backfill the new FG columns of existing batches from their sales-order line.
            migrationBuilder.Sql(@"
UPDATE h SET h.[FgCode] = l.[ItemCode], h.[ItemId] = l.[ItemId]
FROM [app].[QrHeader] h JOIN [sap].[SalesOrderLine] l ON l.[Id] = h.[SalesOrderLineId];");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_DispatchAdviceLine_Id_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdviceLine",
                columns: new[] { "Id", "PrimaryCustomerId" });

            migrationBuilder.CreateTable(
                name: "DispatchAdvicePanel",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    DispatchAdviceLineId = table.Column<int>(type: "int", nullable: false),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: false),
                    LineSeq = table.Column<int>(type: "int", nullable: false),
                    AllocatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    AllocatedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispatchAdvicePanel", x => x.Id);
                    table.CheckConstraint("CK_DispatchAdvicePanel_Seq", "[LineSeq] > 0");
                    table.ForeignKey(
                        name: "FK_DispatchAdvicePanel_DispatchAdviceLine_DispatchAdviceLineId_PrimaryCustomerId",
                        columns: x => new { x.DispatchAdviceLineId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "DispatchAdviceLine",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdvicePanel_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdvicePanel_QrPanel_QrPanelId_PrimaryCustomerId",
                        columns: x => new { x.QrPanelId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispatchAdvicePanel_User_AllocatedByUserId",
                        column: x => x.AllocatedByUserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FgPanelSequence",
                schema: "app",
                columns: table => new
                {
                    FgCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LastNo = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FgPanelSequence", x => x.FgCode);
                    table.CheckConstraint("CK_FgPanelSequence_LastNo", "[LastNo] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "QrPrintBatch",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    BatchNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Layout = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrPrintBatch", x => x.Id);
                    table.UniqueConstraint("AK_QrPrintBatch_Id_PrimaryCustomerId", x => new { x.Id, x.PrimaryCustomerId });
                    table.ForeignKey(
                        name: "FK_QrPrintBatch_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SapEventInbox",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObjectType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DocEntry = table.Column<int>(type: "int", nullable: false),
                    LineNum = table.Column<int>(type: "int", nullable: true),
                    PayloadHash = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SapEventInbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SpecialApproval",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    FgCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ApprovedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialApproval", x => x.Id);
                    table.CheckConstraint("CK_SpecialApproval_Reason", "LEN(LTRIM(RTRIM([Reason]))) >= 5");
                    table.ForeignKey(
                        name: "FK_SpecialApproval_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SpecialApproval_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SpecialApproval_User_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrPrintBatchItem",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrintBatchId = table.Column<int>(type: "int", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: false),
                    ItemNo = table.Column<int>(type: "int", nullable: false),
                    IsReprint = table.Column<bool>(type: "bit", nullable: false),
                    PrintedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrPrintBatchItem", x => x.Id);
                    table.CheckConstraint("CK_QrPrintBatchItem_No", "[ItemNo] > 0");
                    table.ForeignKey(
                        name: "FK_QrPrintBatchItem_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPrintBatchItem_QrPanel_QrPanelId_PrimaryCustomerId",
                        columns: x => new { x.QrPanelId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPrintBatchItem_QrPrintBatch_PrintBatchId_PrimaryCustomerId",
                        columns: x => new { x.PrintBatchId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPrintBatch",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrGenerationRun",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Trigger = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: true),
                    SalesOrderLineId = table.Column<int>(type: "int", nullable: true),
                    FgCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Basis = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    SpecialApprovalId = table.Column<int>(type: "int", nullable: true),
                    AsBuiltLockId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    RequestedPanels = table.Column<int>(type: "int", nullable: false),
                    CreatedPanels = table.Column<int>(type: "int", nullable: false),
                    SkippedExisting = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrGenerationRun", x => x.Id);
                    table.CheckConstraint("CK_QrGenerationRun_Counts", "[RequestedPanels] >= 0 AND [CreatedPanels] >= 0 AND [SkippedExisting] >= 0");
                    table.CheckConstraint("CK_QrGenerationRun_SoLessReason", "[Trigger] <> 'SalesOrderLess' OR ([Reason] IS NOT NULL AND LEN(LTRIM(RTRIM([Reason]))) >= 5)");
                    table.ForeignKey(
                        name: "FK_QrGenerationRun_AsBuiltLock_AsBuiltLockId",
                        column: x => x.AsBuiltLockId,
                        principalSchema: "app",
                        principalTable: "AsBuiltLock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrGenerationRun_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrGenerationRun_SalesOrderLine_SalesOrderLineId_SalesOrderId",
                        columns: x => new { x.SalesOrderLineId, x.SalesOrderId },
                        principalSchema: "sap",
                        principalTable: "SalesOrderLine",
                        principalColumns: new[] { "Id", "SalesOrderId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrGenerationRun_SalesOrder_SalesOrderId_PrimaryCustomerId",
                        columns: x => new { x.SalesOrderId, x.PrimaryCustomerId },
                        principalSchema: "sap",
                        principalTable: "SalesOrder",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrGenerationRun_SpecialApproval_SpecialApprovalId",
                        column: x => x.SpecialApprovalId,
                        principalSchema: "app",
                        principalTable: "SpecialApproval",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QrPanelHistory",
                schema: "log",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QrPanelId = table.Column<long>(type: "bigint", nullable: false),
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    Event = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FromStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    ToStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    GenerationRunId = table.Column<long>(type: "bigint", nullable: true),
                    PrintBatchId = table.Column<int>(type: "int", nullable: true),
                    DispatchAdviceId = table.Column<int>(type: "int", nullable: true),
                    ActorUserId = table.Column<int>(type: "int", nullable: true),
                    ActorKind = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrPanelHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrPanelHistory_DispatchAdvice_DispatchAdviceId",
                        column: x => x.DispatchAdviceId,
                        principalSchema: "app",
                        principalTable: "DispatchAdvice",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPanelHistory_QrGenerationRun_GenerationRunId",
                        column: x => x.GenerationRunId,
                        principalSchema: "app",
                        principalTable: "QrGenerationRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPanelHistory_QrPanel_QrPanelId_PrimaryCustomerId",
                        columns: x => new { x.QrPanelId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "QrPanel",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPanelHistory_QrPrintBatch_PrintBatchId",
                        column: x => x.PrintBatchId,
                        principalSchema: "app",
                        principalTable: "QrPrintBatch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QrPanelHistory_User_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "app",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_GenerationRunId",
                schema: "app",
                table: "QrPanel",
                column: "GenerationRunId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_PanelCode",
                schema: "app",
                table: "QrPanel",
                column: "PanelCode",
                unique: true,
                filter: "[PanelCode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_FgCode",
                schema: "app",
                table: "QrHeader",
                column: "FgCode");

            migrationBuilder.CreateIndex(
                name: "IX_QrHeader_ItemId",
                schema: "app",
                table: "QrHeader",
                column: "ItemId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QrHeader_SourceShape",
                schema: "app",
                table: "QrHeader",
                sql: "([SourceType] = 'SalesOrder' AND [SalesOrderId] IS NOT NULL AND [SalesOrderLineId] IS NOT NULL) OR ([SourceType] = 'SalesOrderLess' AND [SalesOrderId] IS NULL AND [SalesOrderLineId] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvicePanel_AllocatedByUserId",
                schema: "app",
                table: "DispatchAdvicePanel",
                column: "AllocatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvicePanel_DispatchAdviceLineId",
                schema: "app",
                table: "DispatchAdvicePanel",
                column: "DispatchAdviceLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvicePanel_DispatchAdviceLineId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdvicePanel",
                columns: new[] { "DispatchAdviceLineId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvicePanel_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdvicePanel",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DispatchAdvicePanel_QrPanelId_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdvicePanel",
                columns: new[] { "QrPanelId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "UX_DispatchAdvicePanel_ActiveLineSeq",
                schema: "app",
                table: "DispatchAdvicePanel",
                columns: new[] { "DispatchAdviceLineId", "LineSeq" },
                unique: true,
                filter: "[ReleasedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_DispatchAdvicePanel_ActivePanel",
                schema: "app",
                table: "DispatchAdvicePanel",
                column: "QrPanelId",
                unique: true,
                filter: "[ReleasedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_AsBuiltLockId",
                schema: "app",
                table: "QrGenerationRun",
                column: "AsBuiltLockId");

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_PrimaryCustomerId_StartedAtUtc",
                schema: "app",
                table: "QrGenerationRun",
                columns: new[] { "PrimaryCustomerId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_RunKey",
                schema: "app",
                table: "QrGenerationRun",
                column: "RunKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "QrGenerationRun",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_SalesOrderId_SalesOrderLineId",
                schema: "app",
                table: "QrGenerationRun",
                columns: new[] { "SalesOrderId", "SalesOrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_SalesOrderLineId_SalesOrderId",
                schema: "app",
                table: "QrGenerationRun",
                columns: new[] { "SalesOrderLineId", "SalesOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_SpecialApprovalId",
                schema: "app",
                table: "QrGenerationRun",
                column: "SpecialApprovalId");

            migrationBuilder.CreateIndex(
                name: "IX_QrGenerationRun_Status_StartedAtUtc",
                schema: "app",
                table: "QrGenerationRun",
                columns: new[] { "Status", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_ActorUserId",
                schema: "log",
                table: "QrPanelHistory",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_DispatchAdviceId",
                schema: "log",
                table: "QrPanelHistory",
                column: "DispatchAdviceId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_GenerationRunId",
                schema: "log",
                table: "QrPanelHistory",
                column: "GenerationRunId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_PrintBatchId",
                schema: "log",
                table: "QrPanelHistory",
                column: "PrintBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_QrPanelId_OccurredAtUtc",
                schema: "log",
                table: "QrPanelHistory",
                columns: new[] { "QrPanelId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPanelHistory_QrPanelId_PrimaryCustomerId",
                schema: "log",
                table: "QrPanelHistory",
                columns: new[] { "QrPanelId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatch_BatchNo",
                schema: "app",
                table: "QrPrintBatch",
                column: "BatchNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatch_PrimaryCustomerId_Status",
                schema: "app",
                table: "QrPrintBatch",
                columns: new[] { "PrimaryCustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_PrimaryCustomerId",
                schema: "app",
                table: "QrPrintBatchItem",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_PrintBatchId_ItemNo",
                schema: "app",
                table: "QrPrintBatchItem",
                columns: new[] { "PrintBatchId", "ItemNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_PrintBatchId_PrimaryCustomerId",
                schema: "app",
                table: "QrPrintBatchItem",
                columns: new[] { "PrintBatchId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_PrintBatchId_QrPanelId",
                schema: "app",
                table: "QrPrintBatchItem",
                columns: new[] { "PrintBatchId", "QrPanelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_QrPanelId",
                schema: "app",
                table: "QrPrintBatchItem",
                column: "QrPanelId");

            migrationBuilder.CreateIndex(
                name: "IX_QrPrintBatchItem_QrPanelId_PrimaryCustomerId",
                schema: "app",
                table: "QrPrintBatchItem",
                columns: new[] { "QrPanelId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_SapEventInbox_EventKey",
                schema: "app",
                table: "SapEventInbox",
                column: "EventKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SapEventInbox_Status_NextAttemptAtUtc",
                schema: "app",
                table: "SapEventInbox",
                columns: new[] { "Status", "NextAttemptAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SpecialApproval_ApprovedByUserId",
                schema: "app",
                table: "SpecialApproval",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecialApproval_PrimaryCustomerId",
                schema: "app",
                table: "SpecialApproval",
                column: "PrimaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecialApproval_SalesOrderId_PrimaryCustomerId",
                schema: "app",
                table: "SpecialApproval",
                columns: new[] { "SalesOrderId", "PrimaryCustomerId" });

            migrationBuilder.CreateIndex(
                name: "UX_SpecialApproval_OneActive",
                schema: "app",
                table: "SpecialApproval",
                columns: new[] { "SalesOrderId", "FgCode" },
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.AddForeignKey(
                name: "FK_QrHeader_Item_ItemId",
                schema: "app",
                table: "QrHeader",
                column: "ItemId",
                principalSchema: "sap",
                principalTable: "Item",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_QrPanel_QrGenerationRun_GenerationRunId",
                schema: "app",
                table: "QrPanel",
                column: "GenerationRunId",
                principalSchema: "app",
                principalTable: "QrGenerationRun",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Per-FG panel counter starts above everything already issued (highest numeric suffix of PanelCode, or the panel count).
            migrationBuilder.Sql(@"
INSERT INTO [app].[FgPanelSequence] ([FgCode], [LastNo])
SELECT s.[FgCode], CASE WHEN MAX(s.[n]) > COUNT(*) THEN MAX(s.[n]) ELSE COUNT(*) END
FROM (SELECT h.[FgCode],
             CASE WHEN CHARINDEX('-', p.[PanelCode]) > 0
                  THEN ISNULL(TRY_CAST(RIGHT(p.[PanelCode], CHARINDEX('-', REVERSE(p.[PanelCode])) - 1) AS int), 0) ELSE 0 END AS [n]
      FROM [app].[QrPanel] p JOIN [app].[QrHeader] h ON h.[Id] = p.[QrHeaderId] WHERE h.[FgCode] <> '') s
GROUP BY s.[FgCode];");

            // QR code number sequence continues after the highest existing 'QR' + 10 digits code.
            migrationBuilder.Sql(@"
DECLARE @next bigint = (SELECT ISNULL(MAX(CAST(SUBSTRING([QrCode], 3, 10) AS bigint)), 0) + 1 FROM [app].[QrPanel]
                        WHERE [QrCode] LIKE 'QR[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]');
DECLARE @sql nvarchar(200) = N'ALTER SEQUENCE [app].[QrCodeNo] RESTART WITH ' + CAST(@next AS nvarchar(20));
EXEC sp_executesql @sql;");

            // Lifecycle/generation history is append-only, like log.AuditLog.
            migrationBuilder.Sql(@"
CREATE TRIGGER [log].[TR_QrPanelHistory_AppendOnly] ON [log].[QrPanelHistory]
AFTER UPDATE, DELETE AS
BEGIN
    THROW 50002, 'log.QrPanelHistory is append-only: UPDATE and DELETE are not allowed.', 1;
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER [log].[TR_QrPanelHistory_AppendOnly]");

            // Down cannot restore NOT NULL on QrHeader.SalesOrderId/SalesOrderLineId if sales-order-less batches exist.
            migrationBuilder.DropForeignKey(
                name: "FK_QrHeader_Item_ItemId",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropForeignKey(
                name: "FK_QrPanel_QrGenerationRun_GenerationRunId",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropTable(
                name: "DispatchAdvicePanel",
                schema: "app");

            migrationBuilder.DropTable(
                name: "FgPanelSequence",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrPanelHistory",
                schema: "log");

            migrationBuilder.DropTable(
                name: "QrPrintBatchItem",
                schema: "app");

            migrationBuilder.DropTable(
                name: "SapEventInbox",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrGenerationRun",
                schema: "app");

            migrationBuilder.DropTable(
                name: "QrPrintBatch",
                schema: "app");

            migrationBuilder.DropTable(
                name: "SpecialApproval",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "IX_QrPanel_GenerationRunId",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropIndex(
                name: "IX_QrPanel_PanelCode",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropIndex(
                name: "IX_QrHeader_FgCode",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropIndex(
                name: "IX_QrHeader_ItemId",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QrHeader_SourceShape",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_DispatchAdviceLine_Id_PrimaryCustomerId",
                schema: "app",
                table: "DispatchAdviceLine");

            migrationBuilder.DropColumn(
                name: "GenerationRunId",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropColumn(
                name: "FgCode",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropColumn(
                name: "ItemId",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropColumn(
                name: "SourceType",
                schema: "app",
                table: "QrHeader");

            migrationBuilder.DropSequence(
                name: "QrCodeNo",
                schema: "app");

            migrationBuilder.AlterColumn<int>(
                name: "SalesOrderLineId",
                schema: "app",
                table: "QrHeader",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SalesOrderId",
                schema: "app",
                table: "QrHeader",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
