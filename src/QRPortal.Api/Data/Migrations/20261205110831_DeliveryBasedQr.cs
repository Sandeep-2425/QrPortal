using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryBasedQr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeliveryNoteLineId",
                schema: "app",
                table: "QrPanel",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeliverySequence",
                schema: "app",
                table: "QrPanel",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InvalidatedAtUtc",
                schema: "app",
                table: "QrPanel",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvalidatedReason",
                schema: "app",
                table: "QrPanel",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrPanel_DeliveryNoteLineId_DeliverySequence",
                schema: "app",
                table: "QrPanel",
                columns: new[] { "DeliveryNoteLineId", "DeliverySequence" },
                unique: true,
                filter: "[DeliveryNoteLineId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_QrPanel_DeliveryNoteLine_DeliveryNoteLineId",
                schema: "app",
                table: "QrPanel",
                column: "DeliveryNoteLineId",
                principalSchema: "sap",
                principalTable: "DeliveryNoteLine",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QrPanel_DeliveryNoteLine_DeliveryNoteLineId",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropIndex(
                name: "IX_QrPanel_DeliveryNoteLineId_DeliverySequence",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropColumn(
                name: "DeliveryNoteLineId",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropColumn(
                name: "DeliverySequence",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropColumn(
                name: "InvalidatedAtUtc",
                schema: "app",
                table: "QrPanel");

            migrationBuilder.DropColumn(
                name: "InvalidatedReason",
                schema: "app",
                table: "QrPanel");
        }
    }
}
