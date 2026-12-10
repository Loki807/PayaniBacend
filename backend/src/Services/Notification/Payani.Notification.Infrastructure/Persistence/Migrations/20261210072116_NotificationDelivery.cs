using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payani.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookingContacts",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    TripId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ContactPhone = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Language = table.Column<byte>(type: "tinyint", nullable: false),
                    FromName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ToName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Seats = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DepartureUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                    RemindedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingContacts", x => x.Id);
                });

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000010"),
                column: "Body",
                value: "Payani booking {{reference}} is cancelled. Refund: LKR {{refund}}. Card refunds take 5-7 working days.");

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000011"),
                column: "Body",
                value: "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பித் தொகை: LKR {{refund}}. அட்டைப் பணம் 5-7 வேலை நாட்களில் வரும்.");

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000012"),
                column: "Body",
                value: "Payani වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම: LKR {{refund}}. කාඩ්පත් ගෙවීම් වැඩ කරන දින 5-7 කින් ලැබේ.");

            migrationBuilder.InsertData(
                schema: "notify",
                table: "Templates",
                columns: new[] { "Id", "Body", "Channel", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsActive", "IsDeleted", "Key", "Language", "Subject", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("60000000-0000-4000-8000-000000000022"), "{{from}} to {{to}} is on the way. Tap to follow the vehicle live.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.started", (byte)1, "Your trip has started", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000023"), "{{from}} முதல் {{to}} வரையான பயணம் புறப்பட்டுவிட்டது. வாகனத்தை நேரலையில் பார்க்கத் தட்டவும்.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.started", (byte)2, "உங்கள் பயணம் தொடங்கியது", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000024"), "{{from}} සිට {{to}} දක්වා ගමන ආරම්භ විය. වාහනය සජීවීව බැලීමට තට්ටු කරන්න.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.started", (byte)3, "ඔබගේ ගමන ආරම්භ විය", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000025"), "{{operator}} offers LKR {{price}} for your trip. Tap to compare quotes and accept one.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "hire.quote", (byte)1, "New quote", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000026"), "{{operator}} உங்கள் பயணத்திற்கு LKR {{price}} வழங்குகிறது. விலைகளை ஒப்பிட்டு ஒன்றை ஏற்கத் தட்டவும்.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "hire.quote", (byte)2, "புதிய விலைக்குறிப்பு", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000027"), "{{operator}} ඔබගේ ගමනට LKR {{price}} ක් ඉදිරිපත් කරයි. මිල සසඳා එකක් පිළිගැනීමට තට්ටු කරන්න.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "hire.quote", (byte)3, "නව මිල ගණන්", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000028"), "Hello {{name}},\n\nYour booking {{reference}} is confirmed.\n\nTrip: {{from}} to {{to}}\nDate: {{date}} at {{time}}\nSeats: {{seats}}\nTotal: LKR {{amount}}\n\nYour QR tickets: {{link}}\nShow the QR code to the driver when you board, and be at the pickup point 15 minutes early.\n\nThank you for travelling with Payani.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)1, "Your Payani booking {{reference}} is confirmed", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000029"), "வணக்கம் {{name}},\n\nஉங்கள் முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது.\n\nபயணம்: {{from}} முதல் {{to}} வரை\nதிகதி: {{date}}, நேரம் {{time}}\nஇருக்கைகள்: {{seats}}\nமொத்தம்: LKR {{amount}}\n\nஉங்கள் QR டிக்கெட்டுகள்: {{link}}\nஏறும்போது சாரதியிடம் QR குறியீட்டைக் காட்டவும். ஏறும் இடத்திற்கு 15 நிமிடங்கள் முன்னதாக வரவும்.\n\nPayani உடன் பயணிப்பதற்கு நன்றி.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)2, "உங்கள் Payani முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000030"), "ආයුබෝවන් {{name}},\n\nඔබගේ වෙන්කිරීම {{reference}} තහවුරු කළා.\n\nගමන: {{from}} සිට {{to}} දක්වා\nදිනය: {{date}}, වේලාව {{time}}\nආසන: {{seats}}\nමුළු මුදල: LKR {{amount}}\n\nඔබගේ QR ටිකට්පත්: {{link}}\nගොඩවන විට රියදුරුට QR කේතය පෙන්වන්න. ගොඩවන ස්ථානයට මිනිත්තු 15 කට කලින් පැමිණෙන්න.\n\nPayani සමඟ ගමන් කිරීම ගැන ස්තූතියි.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)3, "ඔබගේ Payani වෙන්කිරීම {{reference}} තහවුරුයි", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000031"), "Your booking {{reference}} ({{from}} to {{to}}, {{date}} at {{time}}) is cancelled.\n\nRefund: LKR {{refund}}. Card refunds reach your account in 5-7 working days.\n\nIf you did not ask for this, please contact Payani support.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)1, "Payani booking {{reference}} is cancelled", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000032"), "உங்கள் முன்பதிவு {{reference}} ({{from}} முதல் {{to}} வரை, {{date}} {{time}}) ரத்துசெய்யப்பட்டது.\n\nதிருப்பிச் செலுத்தும் தொகை: LKR {{refund}}. அட்டை மூலம் செலுத்திய பணம் 5-7 வேலை நாட்களில் உங்கள் கணக்கிற்கு வரும்.\n\nஇதை நீங்கள் கேட்கவில்லை என்றால் Payani உதவி சேவையைத் தொடர்புகொள்ளவும்.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)2, "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000033"), "ඔබගේ වෙන්කිරීම {{reference}} ({{from}} සිට {{to}} දක්වා, {{date}} {{time}}) අවලංගු කළා.\n\nආපසු ගෙවීම: LKR {{refund}}. කාඩ්පත් ගෙවීම් වැඩ කරන දින 5-7 ක් ඇතුළත ඔබගේ ගිණුමට ලැබේ.\n\nඔබ මෙය ඉල්ලුවේ නැත්නම් Payani සහාය සේවාව අමතන්න.", (byte)3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)3, "Payani වෙන්කිරීම {{reference}} අවලංගුයි", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingContacts_IsCancelled_RemindedAt_DepartureUtc",
                schema: "notify",
                table: "BookingContacts",
                columns: new[] { "IsCancelled", "RemindedAt", "DepartureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingContacts_TripId",
                schema: "notify",
                table: "BookingContacts",
                column: "TripId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingContacts",
                schema: "notify");

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000022"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000023"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000024"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000025"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000026"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000027"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000028"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000029"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000030"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000031"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000032"));

            migrationBuilder.DeleteData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000033"));

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000010"),
                column: "Body",
                value: "Payani booking {{reference}} is cancelled. Refund: LKR {{refund}}. It reaches your card in 5-7 working days.");

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000011"),
                column: "Body",
                value: "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பிச் செலுத்தும் தொகை: LKR {{refund}}. 5-7 வேலை நாட்களில் உங்கள் அட்டைக்கு வரும்.");

            migrationBuilder.UpdateData(
                schema: "notify",
                table: "Templates",
                keyColumn: "Id",
                keyValue: new Guid("60000000-0000-4000-8000-000000000012"),
                column: "Body",
                value: "Payani වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම: LKR {{refund}}. වැඩ කරන දින 5-7 ක් ඇතුළත ඔබගේ කාඩ්පතට ලැබේ.");
        }
    }
}
