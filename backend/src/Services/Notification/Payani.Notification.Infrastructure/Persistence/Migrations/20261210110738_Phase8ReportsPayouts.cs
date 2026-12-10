using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payani.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8ReportsPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RouteId",
                schema: "notify",
                table: "BookingContacts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AudienceMembers",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Language = table.Column<byte>(type: "tinyint", nullable: false),
                    IsCustomer = table.Column<bool>(type: "bit", nullable: false),
                    IsOwner = table.Column<bool>(type: "bit", nullable: false),
                    IsDriver = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AudienceMembers", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "notify",
                table: "Templates",
                columns: new[] { "Id", "Body", "Channel", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsActive", "IsDeleted", "Key", "Language", "Subject", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("60000000-0000-4000-8000-000000000034"), "Payani paid LKR {{amount}} to your bank for {{from}} to {{to}}. Bank reference: {{reference}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "payout.paid", (byte)1, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000035"), "{{from}} முதல் {{to}} வரையான காலத்துக்கு LKR {{amount}} உங்கள் வங்கிக் கணக்கில் Payani செலுத்தியது. வங்கி குறிப்பு: {{reference}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "payout.paid", (byte)2, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000036"), "{{from}} සිට {{to}} දක්වා කාලය සඳහා LKR {{amount}} Payani ඔබගේ බැංකු ගිණුමට ගෙවීය. බැංකු යොමුව: {{reference}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "payout.paid", (byte)3, null, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingContacts_RouteId",
                schema: "notify",
                table: "BookingContacts",
                column: "RouteId",
                filter: "[RouteId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AudienceMembers_OwnerId",
                schema: "notify",
                table: "AudienceMembers",
                column: "OwnerId",
                filter: "[OwnerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AudienceMembers_PhoneNumber",
                schema: "notify",
                table: "AudienceMembers",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AudienceMembers_UserId",
                schema: "notify",
                table: "AudienceMembers",
                column: "UserId",
                filter: "[UserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AudienceMembers",
                schema: "notify");

            migrationBuilder.DropIndex(
                name: "IX_BookingContacts_RouteId",
                schema: "notify",
                table: "BookingContacts");

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000034"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000035"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000036"));

            migrationBuilder.DropColumn(
                name: "RouteId",
                schema: "notify",
                table: "BookingContacts");
        }
    }
}
