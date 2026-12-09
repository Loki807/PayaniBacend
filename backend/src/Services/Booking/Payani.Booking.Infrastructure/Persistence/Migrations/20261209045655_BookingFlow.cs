using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payani.Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ArrivalUtc",
                schema: "booking",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DropPointName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FromStopId",
                schema: "booking",
                table: "Bookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FromStopName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperatorName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PickupPointName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundTerms",
                schema: "booking",
                table: "Bookings",
                type: "varchar(200)",
                unicode: false,
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RouteName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ToStopId",
                schema: "booking",
                table: "Bookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToStopName",
                schema: "booking",
                table: "Bookings",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Settings",
                schema: "booking",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    CashEnabled = table.Column<bool>(type: "bit", nullable: false),
                    PayHereEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CashLimitPerBooking = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                    table.CheckConstraint("CK_Settings_Singleton", "[Id] = 1");
                });

            migrationBuilder.InsertData(
                schema: "booking",
                table: "Settings",
                columns: new[] { "Id", "CashEnabled", "CashLimitPerBooking", "PayHereEnabled", "UpdatedAt" },
                values: new object[] { 1, true, 25000m, true, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Settings",
                schema: "booking");

            migrationBuilder.DropColumn(
                name: "ArrivalUtc",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "DropPointName",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "FromStopId",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "FromStopName",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "OperatorName",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PickupPointName",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "RefundTerms",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "RouteName",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ToStopId",
                schema: "booking",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ToStopName",
                schema: "booking",
                table: "Bookings");
        }
    }
}
