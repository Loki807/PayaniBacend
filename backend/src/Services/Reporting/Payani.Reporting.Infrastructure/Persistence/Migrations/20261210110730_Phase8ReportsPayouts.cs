using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payani.Reporting.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8ReportsPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PlatformRevenue",
                schema: "report",
                table: "DailySales",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "OperatorName",
                schema: "report",
                table: "BookingFacts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PlatformRevenue",
                schema: "report",
                table: "BookingFacts",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RouteName",
                schema: "report",
                table: "BookingFacts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PendingCommissions",
                schema: "report",
                columns: table => new
                {
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendingCommissions", x => x.BookingId);
                });

            migrationBuilder.CreateTable(
                name: "Routes",
                schema: "report",
                columns: table => new
                {
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromCity = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ToCity = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routes", x => x.RouteId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PendingCommissions",
                schema: "report");

            migrationBuilder.DropTable(
                name: "Routes",
                schema: "report");

            migrationBuilder.DropColumn(
                name: "PlatformRevenue",
                schema: "report",
                table: "DailySales");

            migrationBuilder.DropColumn(
                name: "OperatorName",
                schema: "report",
                table: "BookingFacts");

            migrationBuilder.DropColumn(
                name: "PlatformRevenue",
                schema: "report",
                table: "BookingFacts");

            migrationBuilder.DropColumn(
                name: "RouteName",
                schema: "report",
                table: "BookingFacts");
        }
    }
}
