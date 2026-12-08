using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payani.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "notify");

            migrationBuilder.EnsureSchema(
                name: "messaging");

            migrationBuilder.CreateTable(
                name: "Campaigns",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Audience = table.Column<byte>(type: "tinyint", nullable: false),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TitleEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    TitleTa = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    TitleSi = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BodyEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    BodyTa = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    BodySi = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    RecipientCount = table.Column<int>(type: "int", nullable: false),
                    SentCount = table.Column<int>(type: "int", nullable: false),
                    FailedCount = table.Column<int>(type: "int", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campaigns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DeviceTokens",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Token = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    Platform = table.Column<byte>(type: "tinyint", nullable: false),
                    AppName = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Language = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceTokens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InboxState",
                schema: "messaging",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Received = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiveCount = table.Column<int>(type: "int", nullable: false),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Consumed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxState", x => x.Id);
                    table.UniqueConstraint("AK_InboxState_MessageId_ConsumerId", x => new { x.MessageId, x.ConsumerId });
                });

            migrationBuilder.CreateTable(
                name: "OutboxState",
                schema: "messaging",
                columns: table => new
                {
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxState", x => x.OutboxId);
                });

            migrationBuilder.CreateTable(
                name: "Templates",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "varchar(60)", unicode: false, maxLength: 60, nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Language = table.Column<byte>(type: "tinyint", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Templates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                schema: "notify",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TemplateKey = table.Column<string>(type: "varchar(60)", unicode: false, maxLength: 60, nullable: true),
                    Language = table.Column<byte>(type: "tinyint", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CorrelationId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ProviderMessageId = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Messages_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalSchema: "notify",
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                schema: "messaging",
                columns: table => new
                {
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnqueueTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InboxMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InboxConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DestinationAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResponseAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FaultAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.SequenceNumber);
                    table.ForeignKey(
                        name: "FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId",
                        columns: x => new { x.InboxMessageId, x.InboxConsumerId },
                        principalSchema: "messaging",
                        principalTable: "InboxState",
                        principalColumns: new[] { "MessageId", "ConsumerId" });
                    table.ForeignKey(
                        name: "FK_OutboxMessage_OutboxState_OutboxId",
                        column: x => x.OutboxId,
                        principalSchema: "messaging",
                        principalTable: "OutboxState",
                        principalColumn: "OutboxId");
                });

            migrationBuilder.InsertData(
                schema: "notify",
                table: "Templates",
                columns: new[] { "Id", "Body", "Channel", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsActive", "IsDeleted", "Key", "Language", "Subject", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("60000000-0000-4000-8000-000000000001"), "{{code}} is your Payani login code. It expires in {{minutes}} minutes. Do not share it with anyone.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "otp.login", (byte)1, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000002"), "{{code}} உங்கள் Payani உள்நுழைவு குறியீடு. இது {{minutes}} நிமிடங்களில் காலாவதியாகும். யாருடனும் பகிர வேண்டாம்.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "otp.login", (byte)2, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000003"), "{{code}} ඔබගේ Payani පිවිසුම් කේතයයි. එය මිනිත්තු {{minutes}} කින් කල් ඉකුත් වේ. කිසිවෙකු සමඟ බෙදා නොගන්න.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "otp.login", (byte)3, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000004"), "Payani booking {{reference}} confirmed. {{from}} to {{to}}, {{date}} {{time}}. Seats: {{seats}}. Ticket: {{link}}", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)1, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000005"), "Payani முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது. {{from}} முதல் {{to}} வரை, {{date}} {{time}}. இருக்கைகள்: {{seats}}. டிக்கெட்: {{link}}", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)2, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000006"), "Payani වෙන්කිරීම {{reference}} තහවුරු කළා. {{from}} සිට {{to}} දක්වා, {{date}} {{time}}. ආසන: {{seats}}. ටිකට්පත: {{link}}", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)3, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000007"), "{{from}} to {{to}} on {{date}} at {{time}}. Seats {{seats}}. Show your QR ticket when boarding.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)1, "Booking confirmed", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000008"), "{{date}} அன்று {{time}} மணிக்கு {{from}} முதல் {{to}} வரை. இருக்கைகள் {{seats}}. ஏறும்போது QR டிக்கெட்டைக் காட்டவும்.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)2, "முன்பதிவு உறுதிசெய்யப்பட்டது", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000009"), "{{date}} {{time}} ට {{from}} සිට {{to}} දක්වා. ආසන {{seats}}. ගොඩවන විට QR ටිකට්පත පෙන්වන්න.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.confirmed", (byte)3, "වෙන්කිරීම තහවුරුයි", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000010"), "Payani booking {{reference}} is cancelled. Refund: LKR {{refund}}. It reaches your card in 5-7 working days.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)1, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000011"), "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பிச் செலுத்தும் தொகை: LKR {{refund}}. 5-7 வேலை நாட்களில் உங்கள் அட்டைக்கு வரும்.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)2, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000012"), "Payani වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම: LKR {{refund}}. වැඩ කරන දින 5-7 ක් ඇතුළත ඔබගේ කාඩ්පතට ලැබේ.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)3, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000013"), "Booking {{reference}} is cancelled. Refund LKR {{refund}}.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)1, "Booking cancelled", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000014"), "முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பித் தொகை LKR {{refund}}.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)2, "முன்பதிவு ரத்துசெய்யப்பட்டது", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000015"), "වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම LKR {{refund}}.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "booking.cancelled", (byte)3, "වෙන්කිරීම අවලංගුයි", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000016"), "{{from}} to {{to}} leaves at {{time}}. Pickup: {{pickup}}. Please be there 15 minutes early.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)1, "Your trip is soon", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000017"), "{{from}} முதல் {{to}} வரை {{time}} மணிக்குப் புறப்படும். ஏறும் இடம்: {{pickup}}. 15 நிமிடங்கள் முன்னதாக வரவும்.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)2, "உங்கள் பயணம் விரைவில்", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000018"), "{{from}} සිට {{to}} දක්වා {{time}} ට පිටත් වේ. ගොඩවන ස්ථානය: {{pickup}}. මිනිත්තු 15 කට කලින් පැමිණෙන්න.", (byte)2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)3, "ඔබගේ ගමන ළඟයි", null, null },
                    { new Guid("60000000-0000-4000-8000-000000000019"), "Reminder: Payani {{reference}}, {{from}} to {{to}} at {{time}}. Pickup: {{pickup}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)1, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000020"), "நினைவூட்டல்: Payani {{reference}}, {{from}} முதல் {{to}} வரை {{time}} மணிக்கு. ஏறும் இடம்: {{pickup}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)2, null, null, null },
                    { new Guid("60000000-0000-4000-8000-000000000021"), "මතක් කිරීම: Payani {{reference}}, {{from}} සිට {{to}} දක්වා {{time}} ට. ගොඩවන ස්ථානය: {{pickup}}.", (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "trip.reminder", (byte)3, null, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_IsDeleted",
                schema: "notify",
                table: "Campaigns",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_Status_ScheduledAt",
                schema: "notify",
                table: "Campaigns",
                columns: new[] { "Status", "ScheduledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_Token",
                schema: "notify",
                table: "DeviceTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_UserId_IsActive",
                schema: "notify",
                table: "DeviceTokens",
                columns: new[] { "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_InboxState_Delivered",
                schema: "messaging",
                table: "InboxState",
                column: "Delivered");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_CampaignId",
                schema: "notify",
                table: "Messages",
                column: "CampaignId",
                filter: "[CampaignId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_CorrelationId",
                schema: "notify",
                table: "Messages",
                column: "CorrelationId",
                filter: "[CorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_Status_CreatedAt",
                schema: "notify",
                table: "Messages",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_UserId_CreatedAt",
                schema: "notify",
                table: "Messages",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_EnqueueTime",
                schema: "messaging",
                table: "OutboxMessage",
                column: "EnqueueTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_ExpirationTime",
                schema: "messaging",
                table: "OutboxMessage",
                column: "ExpirationTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber",
                schema: "messaging",
                table: "OutboxMessage",
                columns: new[] { "InboxMessageId", "InboxConsumerId", "SequenceNumber" },
                unique: true,
                filter: "[InboxMessageId] IS NOT NULL AND [InboxConsumerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_OutboxId_SequenceNumber",
                schema: "messaging",
                table: "OutboxMessage",
                columns: new[] { "OutboxId", "SequenceNumber" },
                unique: true,
                filter: "[OutboxId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxState_Created",
                schema: "messaging",
                table: "OutboxState",
                column: "Created");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_IsDeleted",
                schema: "notify",
                table: "Templates",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_Key_Channel_Language",
                schema: "notify",
                table: "Templates",
                columns: new[] { "Key", "Channel", "Language" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceTokens",
                schema: "notify");

            migrationBuilder.DropTable(
                name: "Messages",
                schema: "notify");

            migrationBuilder.DropTable(
                name: "OutboxMessage",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "Templates",
                schema: "notify");

            migrationBuilder.DropTable(
                name: "Campaigns",
                schema: "notify");

            migrationBuilder.DropTable(
                name: "InboxState",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "OutboxState",
                schema: "messaging");
        }
    }
}
