using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using QRPortal.Api.Data;

#nullable disable

namespace QRPortal.Api.Data.Migrations
{
    /// <summary>Seed data only: the Auditor role (FRD section 12) and the four QR document folders (FRD section 8).</summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261203120000_AuditorRoleAndDocumentFolders")]
    public partial class AuditorRoleAndDocumentFolders : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(schema: "app", table: "Role", columns: new[] { "Id", "Description", "Name" },
                columnTypes: new[] { "int", "nvarchar(200)", "nvarchar(50)" },
                values: new object[] { 5, "Read-only audit access to all records", "Auditor" });

            migrationBuilder.InsertData(schema: "app", table: "DocumentType", columns: new[] { "Id", "IsActive", "Name" },
                columnTypes: new[] { "int", "bit", "nvarchar(100)" },
                values: new object[,]
                {
                    { 1, true, "As-built Drawings" },
                    { 2, true, "ITRs" },
                    { 3, true, "MOMs" },
                    { 4, true, "Warranty Certificate" }
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(schema: "app", table: "Role", keyColumn: "Id", keyColumnType: "int", keyValue: 5);
            migrationBuilder.DeleteData(schema: "app", table: "DocumentType", keyColumn: "Id", keyColumnType: "int", keyValues: new object[] { 1 });
            migrationBuilder.DeleteData(schema: "app", table: "DocumentType", keyColumn: "Id", keyColumnType: "int", keyValues: new object[] { 2 });
            migrationBuilder.DeleteData(schema: "app", table: "DocumentType", keyColumn: "Id", keyColumnType: "int", keyValues: new object[] { 3 });
            migrationBuilder.DeleteData(schema: "app", table: "DocumentType", keyColumn: "Id", keyColumnType: "int", keyValues: new object[] { 4 });
        }
    }
}
