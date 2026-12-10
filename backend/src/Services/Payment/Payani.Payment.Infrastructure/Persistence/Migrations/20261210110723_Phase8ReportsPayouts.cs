using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payani.Payment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8ReportsPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payouts_OwnerId_PeriodStart",
                schema: "payment",
                table: "Payouts");

            migrationBuilder.CreateTable(
                name: "OwnerPayees",
                schema: "payment",
                columns: table => new
                {
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BranchName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AccountName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AccountNumber = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnerPayees", x => x.OwnerId);
                });

            migrationBuilder.InsertData(
                schema: "payment",
                table: "OwnerPayees",
                columns: new[] { "OwnerId", "AccountName", "AccountNumber", "BankName", "BranchName", "BusinessName", "PhoneNumber", "UpdatedAt" },
                values: new object[] { new Guid("20000000-0000-4000-8000-000000000001"), "Yarl Express (Pvt) Ltd", "0000123456", "Bank of Ceylon", "Jaffna", "Yarl Express", "+94770000020", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_OwnerId_PeriodStart",
                schema: "payment",
                table: "Payouts",
                columns: new[] { "OwnerId", "PeriodStart" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [Status] IN (1, 2, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OwnerPayees",
                schema: "payment");

            migrationBuilder.DropIndex(
                name: "IX_Payouts_OwnerId_PeriodStart",
                schema: "payment",
                table: "Payouts");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_OwnerId_PeriodStart",
                schema: "payment",
                table: "Payouts",
                columns: new[] { "OwnerId", "PeriodStart" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [Status] <> 5");
        }
    }
}
