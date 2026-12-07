using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <summary>
    /// Self-registration for Primary Customers and Auditors on the existing app.User table (no new user table).
    /// Existing accounts become RegistrationStatus = 'Approved', so nothing changes for them.
    /// The type-scope check now lets a primary customer login exist without a tenant only while it is not approved.
    /// Written by hand: the previous migration has no target model, so a generated diff would recreate the whole schema.
    /// </summary>
    public partial class SelfRegistration : Migration
    {
        private const string OldTypeScope =
            "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NOT NULL)";
        private const string NewTypeScope =
            "([UserType]='Internal' AND [PrimaryCustomerId] IS NULL AND [SecondaryCustomerId] IS NULL) OR ([UserType]='PrimaryCustomer' AND [SecondaryCustomerId] IS NULL AND ([PrimaryCustomerId] IS NOT NULL OR [RegistrationStatus]<>'Approved')) OR ([UserType]='SecondaryCustomer' AND [PrimaryCustomerId] IS NOT NULL AND [SecondaryCustomerId] IS NOT NULL)";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_User_TypeScope", schema: "app", table: "User");

            migrationBuilder.AddColumn<string>(name: "Mobile", schema: "app", table: "User",
                type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CompanyName", schema: "app", table: "User",
                type: "nvarchar(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "IsSelfRegistered", schema: "app", table: "User",
                type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(name: "RegistrationStatus", schema: "app", table: "User",
                type: "varchar(30)", unicode: false, maxLength: 30, nullable: false, defaultValue: "Approved");
            migrationBuilder.AddColumn<DateTime>(name: "ReviewedAtUtc", schema: "app", table: "User",
                type: "datetime2", nullable: true);
            migrationBuilder.AddColumn<int>(name: "ReviewedByUserId", schema: "app", table: "User",
                type: "int", nullable: true);
            migrationBuilder.AddColumn<string>(name: "ReviewNote", schema: "app", table: "User",
                type: "nvarchar(500)", maxLength: 500, nullable: true);

            migrationBuilder.CreateIndex(name: "IX_User_Mobile", schema: "app", table: "User",
                column: "Mobile", unique: true, filter: "[Mobile] IS NOT NULL");
            migrationBuilder.CreateIndex(name: "IX_User_RegistrationStatus", schema: "app", table: "User",
                column: "RegistrationStatus");
            migrationBuilder.CreateIndex(name: "IX_User_ReviewedByUserId", schema: "app", table: "User",
                column: "ReviewedByUserId");

            migrationBuilder.AddCheckConstraint(name: "CK_User_TypeScope", schema: "app", table: "User", sql: NewTypeScope);

            migrationBuilder.AddForeignKey(name: "FK_User_User_ReviewedByUserId", schema: "app", table: "User",
                column: "ReviewedByUserId", principalSchema: "app", principalTable: "User", principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rolling back is only possible once no unapproved primary-customer registration is left (they have no tenant).
            migrationBuilder.DropForeignKey(name: "FK_User_User_ReviewedByUserId", schema: "app", table: "User");
            migrationBuilder.DropCheckConstraint(name: "CK_User_TypeScope", schema: "app", table: "User");
            migrationBuilder.DropIndex(name: "IX_User_Mobile", schema: "app", table: "User");
            migrationBuilder.DropIndex(name: "IX_User_RegistrationStatus", schema: "app", table: "User");
            migrationBuilder.DropIndex(name: "IX_User_ReviewedByUserId", schema: "app", table: "User");

            migrationBuilder.DropColumn(name: "Mobile", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "CompanyName", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "IsSelfRegistered", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "RegistrationStatus", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "ReviewedAtUtc", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "ReviewedByUserId", schema: "app", table: "User");
            migrationBuilder.DropColumn(name: "ReviewNote", schema: "app", table: "User");

            migrationBuilder.AddCheckConstraint(name: "CK_User_TypeScope", schema: "app", table: "User", sql: OldTypeScope);
        }
    }
}
