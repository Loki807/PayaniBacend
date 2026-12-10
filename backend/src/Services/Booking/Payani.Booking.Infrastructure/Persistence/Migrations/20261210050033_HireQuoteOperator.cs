using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payani.Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HireQuoteOperator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "VehicleId",
                schema: "booking",
                table: "HireQuotes",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<string>(
                name: "OperatorName",
                schema: "booking",
                table: "HireQuotes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "VehicleDescription",
                schema: "booking",
                table: "HireQuotes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OperatorName",
                schema: "booking",
                table: "HireQuotes");

            migrationBuilder.DropColumn(
                name: "VehicleDescription",
                schema: "booking",
                table: "HireQuotes");

            migrationBuilder.AlterColumn<Guid>(
                name: "VehicleId",
                schema: "booking",
                table: "HireQuotes",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
