using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SalesOrderDetailFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HsnCode",
                schema: "sap",
                table: "SalesOrderLine",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HsnEntry",
                schema: "sap",
                table: "SalesOrderLine",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LineTotalFC",
                schema: "sap",
                table: "SalesOrderLine",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceCurrency",
                schema: "sap",
                table: "SalesOrderLine",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxCode",
                schema: "sap",
                table: "SalesOrderLine",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                schema: "sap",
                table: "SalesOrderLine",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatSum",
                schema: "sap",
                table: "SalesOrderLine",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatSumFC",
                schema: "sap",
                table: "SalesOrderLine",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VisualOrder",
                schema: "sap",
                table: "SalesOrderLine",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WarehouseName",
                schema: "sap",
                table: "SalesOrderLine",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountSum",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountSumFC",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DocRate",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DocTotalFC",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FreightTotal",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FreightTotalFC",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RoundingDiff",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RoundingDiffFC",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SalesPersonCode",
                schema: "sap",
                table: "SalesOrder",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalesPersonName",
                schema: "sap",
                table: "SalesOrder",
                type: "nvarchar(155)",
                maxLength: 155,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatSum",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatSumFC",
                schema: "sap",
                table: "SalesOrder",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HsnCode",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "HsnEntry",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "LineTotalFC",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "PriceCurrency",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "TaxCode",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "VatSum",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "VatSumFC",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "VisualOrder",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "WarehouseName",
                schema: "sap",
                table: "SalesOrderLine");

            migrationBuilder.DropColumn(
                name: "DiscountSum",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "DiscountSumFC",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "DocRate",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "DocTotalFC",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "FreightTotal",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "FreightTotalFC",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "RoundingDiff",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "RoundingDiffFC",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "SalesPersonCode",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "SalesPersonName",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "VatSum",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "VatSumFC",
                schema: "sap",
                table: "SalesOrder");
        }
    }
}
