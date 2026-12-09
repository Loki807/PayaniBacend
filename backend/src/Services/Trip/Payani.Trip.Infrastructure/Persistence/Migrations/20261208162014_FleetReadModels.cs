using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payani.Trip.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FleetReadModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FleetDrivers",
                schema: "trip",
                columns: table => new
                {
                    DriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetDrivers", x => x.DriverId);
                });

            migrationBuilder.CreateTable(
                name: "FleetVehicles",
                schema: "trip",
                columns: table => new
                {
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    VehicleType = table.Column<byte>(type: "tinyint", nullable: false),
                    SeatCount = table.Column<int>(type: "int", nullable: false),
                    HasAirConditioning = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetVehicles", x => x.VehicleId);
                });

            migrationBuilder.CreateTable(
                name: "Operators",
                schema: "trip",
                columns: table => new
                {
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Operators", x => x.OwnerId);
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "FleetDrivers",
                columns: new[] { "DriverId", "FullName", "OwnerId", "PhoneNumber", "UpdatedAt" },
                values: new object[] { new Guid("20000000-0000-4000-8000-000000000101"), "Demo Driver", new Guid("20000000-0000-4000-8000-000000000001"), "+94770000030", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "FleetVehicles",
                columns: new[] { "VehicleId", "HasAirConditioning", "IsActive", "OwnerId", "RegistrationNumber", "SeatCount", "UpdatedAt", "VehicleType" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-4000-8000-000000000201"), true, true, new Guid("20000000-0000-4000-8000-000000000001"), "NP ND-1234", 49, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), (byte)1 },
                    { new Guid("20000000-0000-4000-8000-000000000202"), true, true, new Guid("20000000-0000-4000-8000-000000000001"), "NP PH-5678", 14, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), (byte)2 },
                    { new Guid("20000000-0000-4000-8000-000000000203"), true, true, new Guid("20000000-0000-4000-8000-000000000001"), "NP PJ-9012", 8, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), (byte)2 }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "Operators",
                columns: new[] { "OwnerId", "BusinessName", "IsActive", "UpdatedAt" },
                values: new object[] { new Guid("20000000-0000-4000-8000-000000000001"), "Yarl Express", true, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.CreateIndex(
                name: "IX_FleetDrivers_OwnerId",
                schema: "trip",
                table: "FleetDrivers",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetVehicles_OwnerId",
                schema: "trip",
                table: "FleetVehicles",
                column: "OwnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FleetDrivers",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "FleetVehicles",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "Operators",
                schema: "trip");
        }
    }
}
