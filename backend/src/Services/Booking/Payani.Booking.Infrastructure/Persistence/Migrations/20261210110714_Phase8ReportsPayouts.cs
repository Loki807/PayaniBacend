using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payani.Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8ReportsPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RouteId",
                schema: "booking",
                table: "Bookings",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RouteId",
                schema: "booking",
                table: "Bookings");
        }
    }
}
