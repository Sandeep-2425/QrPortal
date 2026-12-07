using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SecondaryRegistrationAndShipTo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_User_TypeScope",
                schema: "app",
                table: "User");

            migrationBuilder.AddColumn<string>(
                name: "ShipToCode",
                schema: "sap",
                table: "SalesOrder",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SecondaryCustomerShipTo",
                schema: "app",
                columns: table => new
                {
                    PrimaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    ShipToCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SecondaryCustomerId = table.Column<int>(type: "int", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    GrantedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryCustomerShipTo", x => new { x.PrimaryCustomerId, x.ShipToCode });
                    table.ForeignKey(
                        name: "FK_SecondaryCustomerShipTo_PrimaryCustomer_PrimaryCustomerId",
                        column: x => x.PrimaryCustomerId,
                        principalSchema: "app",
                        principalTable: "PrimaryCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecondaryCustomerShipTo_SecondaryCustomer_SecondaryCustomerId_PrimaryCustomerId",
                        columns: x => new { x.SecondaryCustomerId, x.PrimaryCustomerId },
                        principalSchema: "app",
                        principalTable: "SecondaryCustomer",
                        principalColumns: new[] { "Id", "PrimaryCustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_User_TypeScope",
                schema: "app",
                table: "User",
                sql: "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [SecondaryCustomerId] IS NULL AND ([PrimaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved')) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND ([SecondaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved'))");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrder_CustomerId_ShipToCode",
                schema: "sap",
                table: "SalesOrder",
                columns: new[] { "CustomerId", "ShipToCode" });

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerShipTo_SecondaryCustomerId",
                schema: "app",
                table: "SecondaryCustomerShipTo",
                column: "SecondaryCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryCustomerShipTo_SecondaryCustomerId_PrimaryCustomerId",
                schema: "app",
                table: "SecondaryCustomerShipTo",
                columns: new[] { "SecondaryCustomerId", "PrimaryCustomerId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecondaryCustomerShipTo",
                schema: "app");

            migrationBuilder.DropCheckConstraint(
                name: "CK_User_TypeScope",
                schema: "app",
                table: "User");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrder_CustomerId_ShipToCode",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.DropColumn(
                name: "ShipToCode",
                schema: "sap",
                table: "SalesOrder");

            migrationBuilder.AddCheckConstraint(
                name: "CK_User_TypeScope",
                schema: "app",
                table: "User",
                sql: "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [SecondaryCustomerId] IS NULL AND ([PrimaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved')) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NOT NULL)");
        }
    }
}
