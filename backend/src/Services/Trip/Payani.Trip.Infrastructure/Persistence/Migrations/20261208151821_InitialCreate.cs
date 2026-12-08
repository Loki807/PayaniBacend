using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Payani.Trip.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "trip");

            migrationBuilder.EnsureSchema(
                name: "messaging");

            migrationBuilder.CreateTable(
                name: "BookingFeeRules",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TripType = table.Column<byte>(type: "tinyint", nullable: true),
                    FeePerSeat = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingFeeRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CancellationPolicies",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TripType = table.Column<byte>(type: "tinyint", nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CancellationPolicies", x => x.Id);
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
                name: "PricingRules",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TripType = table.Column<byte>(type: "tinyint", nullable: true),
                    Days = table.Column<byte>(type: "tinyint", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    AdjustmentType = table.Column<byte>(type: "tinyint", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SeatLayouts",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    VehicleType = table.Column<byte>(type: "tinyint", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Rows = table.Column<int>(type: "int", nullable: false),
                    Columns = table.Column<int>(type: "int", nullable: false),
                    Decks = table.Column<int>(type: "int", nullable: false),
                    SeatCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeatLayouts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stops",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameTa = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameSi = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    District = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    StopType = table.Column<byte>(type: "tinyint", nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    AirportCode = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stops", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CancellationPolicyRules",
                schema: "trip",
                columns: table => new
                {
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinHoursBeforeDeparture = table.Column<int>(type: "int", nullable: false),
                    RefundPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CancellationPolicyRules", x => new { x.PolicyId, x.MinHoursBeforeDeparture });
                    table.CheckConstraint("CK_CancellationPolicyRules_Percent", "[RefundPercent] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_CancellationPolicyRules_CancellationPolicies_PolicyId",
                        column: x => x.PolicyId,
                        principalSchema: "trip",
                        principalTable: "CancellationPolicies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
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

            migrationBuilder.CreateTable(
                name: "LayoutSeats",
                schema: "trip",
                columns: table => new
                {
                    LayoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Deck = table.Column<int>(type: "int", nullable: false),
                    Row = table.Column<int>(type: "int", nullable: false),
                    Column = table.Column<int>(type: "int", nullable: false),
                    SeatNumber = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    SeatType = table.Column<byte>(type: "tinyint", nullable: false),
                    IsWindow = table.Column<bool>(type: "bit", nullable: false),
                    IsBookable = table.Column<bool>(type: "bit", nullable: false),
                    LadiesOnly = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LayoutSeats", x => new { x.LayoutId, x.Deck, x.Row, x.Column });
                    table.ForeignKey(
                        name: "FK_LayoutSeats_SeatLayouts_LayoutId",
                        column: x => x.LayoutId,
                        principalSchema: "trip",
                        principalTable: "SeatLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PickupPoints",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameTa = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameSi = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Landmark = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PickupPoints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickupPoints_Stops_StopId",
                        column: x => x.StopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Routes",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Slug = table.Column<string>(type: "varchar(80)", unicode: false, maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FromStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistanceKm = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: false),
                    EstimatedDurationMinutes = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Routes_Stops_FromStopId",
                        column: x => x.FromStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Routes_Stops_ToStopId",
                        column: x => x.ToStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TransferRates",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AirportStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Destination = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    VehicleType = table.Column<byte>(type: "tinyint", nullable: false),
                    MaxPassengers = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    HasAirConditioning = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferRates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransferRates_Stops_AirportStopId",
                        column: x => x.AirportStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransferRates_Stops_DestinationStopId",
                        column: x => x.DestinationStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RouteStops",
                schema: "trip",
                columns: table => new
                {
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    StopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinutesFromStart = table.Column<int>(type: "int", nullable: false),
                    DistanceFromStartKm = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: false),
                    AllowsPickup = table.Column<bool>(type: "bit", nullable: false),
                    AllowsDrop = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RouteStops", x => new { x.RouteId, x.Sequence });
                    table.ForeignKey(
                        name: "FK_RouteStops_Routes_RouteId",
                        column: x => x.RouteId,
                        principalSchema: "trip",
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RouteStops_Stops_StopId",
                        column: x => x.StopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Schedules",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultDriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SeatLayoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TripType = table.Column<byte>(type: "tinyint", nullable: false),
                    DepartureTimeLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    Days = table.Column<byte>(type: "tinyint", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    SeatPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    HasAirConditioning = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Schedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Schedules_Routes_RouteId",
                        column: x => x.RouteId,
                        principalSchema: "trip",
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Schedules_SeatLayouts_SeatLayoutId",
                        column: x => x.SeatLayoutId,
                        principalSchema: "trip",
                        principalTable: "SeatLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Trips",
                schema: "trip",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DriverId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SeatLayoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TripType = table.Column<byte>(type: "tinyint", nullable: false),
                    VehicleType = table.Column<byte>(type: "tinyint", nullable: false),
                    ServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DepartureUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ArrivalUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SeatPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    TotalSeats = table.Column<int>(type: "int", nullable: false),
                    HasAirConditioning = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CancellationReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Trips_Routes_RouteId",
                        column: x => x.RouteId,
                        principalSchema: "trip",
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Trips_Schedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalSchema: "trip",
                        principalTable: "Schedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Trips_SeatLayouts_SeatLayoutId",
                        column: x => x.SeatLayoutId,
                        principalSchema: "trip",
                        principalTable: "SeatLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TripFares",
                schema: "trip",
                columns: table => new
                {
                    TripId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStopId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TripFares", x => new { x.TripId, x.FromStopId, x.ToStopId });
                    table.ForeignKey(
                        name: "FK_TripFares_Stops_FromStopId",
                        column: x => x.FromStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TripFares_Stops_ToStopId",
                        column: x => x.ToStopId,
                        principalSchema: "trip",
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TripFares_Trips_TripId",
                        column: x => x.TripId,
                        principalSchema: "trip",
                        principalTable: "Trips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "BookingFeeRules",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "EffectiveFrom", "FeePerSeat", "IsDeleted", "TripType", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("36000000-0000-4000-8000-000000000001"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, new DateOnly(2026, 12, 1), 50m, false, null, null, null },
                    { new Guid("36000000-0000-4000-8000-000000000002"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, new DateOnly(2026, 12, 1), 0m, false, (byte)3, null, null },
                    { new Guid("36000000-0000-4000-8000-000000000003"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, new DateOnly(2026, 12, 1), 0m, false, (byte)4, null, null }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "CancellationPolicies",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsDefault", "IsDeleted", "Name", "TripType", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("34000000-0000-4000-8000-000000000001"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Standard (90% / 50% / 0%)", null, null, null });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "PricingRules",
                columns: new[] { "Id", "AdjustmentType", "CreatedAt", "CreatedBy", "Days", "DeletedAt", "DeletedBy", "IsActive", "IsDeleted", "Name", "Priority", "RouteId", "TripType", "UpdatedAt", "UpdatedBy", "ValidFrom", "ValidTo", "Value" },
                values: new object[] { new Guid("37000000-0000-4000-8000-000000000001"), (byte)1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", (byte)127, null, null, true, false, "Christmas and New Year +10%", 10, null, null, null, null, new DateOnly(2026, 12, 20), new DateOnly(2027, 1, 5), 10m });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "SeatLayouts",
                columns: new[] { "Id", "Columns", "CreatedAt", "CreatedBy", "Decks", "DeletedAt", "DeletedBy", "IsDeleted", "Name", "OwnerId", "Rows", "SeatCount", "UpdatedAt", "UpdatedBy", "VehicleType" },
                values: new object[,]
                {
                    { new Guid("32000000-0000-4000-8000-000000000001"), 5, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", 1, null, null, false, "Bus 49 seats (2+2, back row 5)", null, 13, 49, null, null, (byte)1 },
                    { new Guid("32000000-0000-4000-8000-000000000002"), 4, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", 1, null, null, false, "Van 14 seats (KDH high roof)", null, 5, 14, null, null, (byte)2 }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "Stops",
                columns: new[] { "Id", "AirportCode", "Code", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "District", "IsActive", "IsDeleted", "Latitude", "Longitude", "NameEn", "NameSi", "NameTa", "StopType", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("30000000-0000-4000-8000-000000000001"), null, "JAF", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Jaffna", true, false, 9.661500m, 80.025500m, "Jaffna", "යාපනය", "யாழ்ப்பாணம்", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000002"), null, "KIL", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Kilinochchi", true, false, 9.380300m, 80.377000m, "Kilinochchi", "කිලිනොච්චිය", "கிளிநொச்சி", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000003"), null, "VAV", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Vavuniya", true, false, 8.751400m, 80.497100m, "Vavuniya", "වවුනියාව", "வவுனியா", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000004"), null, "ANU", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Anuradhapura", true, false, 8.311400m, 80.403700m, "Anuradhapura", "අනුරාධපුරය", "அனுராதபுரம்", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000005"), null, "KUR", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Kurunegala", true, false, 7.486300m, 80.364700m, "Kurunegala", "කුරුණෑගල", "குருநாகல்", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000006"), null, "CMB", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Colombo", true, false, 6.927100m, 79.861200m, "Colombo", "කොළඹ", "கொழும்பு", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000007"), null, "PTP", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Jaffna", true, false, 9.816700m, 80.233300m, "Point Pedro", "පේදුරුතුඩුව", "பருத்தித்துறை", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000008"), null, "TRI", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Trincomalee", true, false, 8.587400m, 81.215200m, "Trincomalee", "ත්‍රිකුණාමලය", "திருகோணமலை", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000009"), null, "BAT", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Batticaloa", true, false, 7.731000m, 81.674700m, "Batticaloa", "මඩකලපුව", "மட்டக்களப்பு", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000010"), null, "KAN", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Kandy", true, false, 7.290600m, 80.633700m, "Kandy", "මහනුවර", "கண்டி", (byte)1, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000101"), "CMB", "BIA", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Gampaha", true, false, 7.180800m, 79.884100m, "Bandaranaike International Airport (Katunayake)", "බණ්ඩාරනායක ජාත්‍යන්තර ගුවන්තොටුපළ (කටුනායක)", "பண்டாரநாயக்க சர்வதேச விமான நிலையம் (கட்டுநாயக்க)", (byte)3, null, null },
                    { new Guid("30000000-0000-4000-8000-000000000102"), "JAF", "PAL", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Jaffna", true, false, 9.792300m, 80.070000m, "Jaffna International Airport (Palaly)", "යාපනය ජාත්‍යන්තර ගුවන්තොටුපළ (පලාලි)", "யாழ்ப்பாணம் சர்வதேச விமான நிலையம் (பலாலி)", (byte)3, null, null }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "CancellationPolicyRules",
                columns: new[] { "MinHoursBeforeDeparture", "PolicyId", "RefundPercent" },
                values: new object[,]
                {
                    { 0, new Guid("34000000-0000-4000-8000-000000000001"), 0m },
                    { 6, new Guid("34000000-0000-4000-8000-000000000001"), 50m },
                    { 24, new Guid("34000000-0000-4000-8000-000000000001"), 90m }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "LayoutSeats",
                columns: new[] { "Column", "Deck", "LayoutId", "Row", "IsBookable", "IsWindow", "LadiesOnly", "SeatNumber", "SeatType" },
                values: new object[,]
                {
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 1, false, false, false, "DOOR", (byte)11 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 1, false, false, false, "DRIVER", (byte)10 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 2, true, true, false, "1", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 2, true, false, false, "2", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 2, true, false, false, "3", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 2, true, true, false, "4", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 3, true, true, false, "5", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 3, true, false, false, "6", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 3, true, false, false, "7", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 3, true, true, false, "8", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 4, true, true, false, "9", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 4, true, false, false, "10", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 4, true, false, false, "11", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 4, true, true, false, "12", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 5, true, true, false, "13", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 5, true, false, false, "14", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 5, true, false, false, "15", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 5, true, true, false, "16", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 6, true, true, false, "17", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 6, true, false, false, "18", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 6, true, false, false, "19", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 6, true, true, false, "20", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 7, true, true, false, "21", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 7, true, false, false, "22", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 7, true, false, false, "23", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 7, true, true, false, "24", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 8, true, true, false, "25", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 8, true, false, false, "26", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 8, true, false, false, "27", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 8, true, true, false, "28", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 9, true, true, false, "29", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 9, true, false, false, "30", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 9, true, false, false, "31", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 9, true, true, false, "32", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 10, true, true, false, "33", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 10, true, false, false, "34", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 10, true, false, false, "35", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 10, true, true, false, "36", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 11, true, true, false, "37", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 11, true, false, false, "38", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 11, true, false, false, "39", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 11, true, true, false, "40", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 12, true, true, false, "41", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 12, true, false, false, "42", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 12, true, false, false, "43", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 12, true, true, false, "44", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000001"), 13, true, true, false, "45", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000001"), 13, true, false, false, "46", (byte)1 },
                    { 3, 1, new Guid("32000000-0000-4000-8000-000000000001"), 13, true, false, false, "47", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000001"), 13, true, false, false, "48", (byte)1 },
                    { 5, 1, new Guid("32000000-0000-4000-8000-000000000001"), 13, true, true, false, "49", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000002"), 1, true, true, false, "1", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000002"), 1, false, false, false, "DRIVER", (byte)10 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000002"), 2, true, true, false, "2", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000002"), 2, true, false, false, "3", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000002"), 2, true, true, false, "4", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000002"), 3, true, true, false, "5", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000002"), 3, true, false, false, "6", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000002"), 3, true, true, false, "7", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000002"), 4, true, true, false, "8", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000002"), 4, true, false, false, "9", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000002"), 4, true, true, false, "10", (byte)1 },
                    { 1, 1, new Guid("32000000-0000-4000-8000-000000000002"), 5, true, true, false, "11", (byte)1 },
                    { 2, 1, new Guid("32000000-0000-4000-8000-000000000002"), 5, true, false, false, "12", (byte)1 },
                    { 3, 1, new Guid("32000000-0000-4000-8000-000000000002"), 5, true, false, false, "13", (byte)1 },
                    { 4, 1, new Guid("32000000-0000-4000-8000-000000000002"), 5, true, true, false, "14", (byte)1 }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "PickupPoints",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "IsActive", "IsDeleted", "Landmark", "Latitude", "Longitude", "NameEn", "NameSi", "NameTa", "SortOrder", "StopId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("35000000-0000-4000-8000-000000000001"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Hospital Road", 9.665000m, 80.011000m, "Jaffna Central Bus Stand", "යාපනය මධ්‍යම බස් නැවතුම්පොළ", "யாழ் மத்திய பேருந்து நிலையம்", 1, new Guid("30000000-0000-4000-8000-000000000001"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000002"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Point Pedro Road, main gate", 9.674700m, 80.029600m, "Nallur Kandaswamy Temple", "නල්ලූර් කන්දසාමි කෝවිල", "நல்லூர் கந்தசுவாமி கோவில்", 2, new Guid("30000000-0000-4000-8000-000000000001"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000003"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "KKS Road", 9.745000m, 80.027000m, "Chunnakam Junction", "චුන්නාකම් හන්දිය", "சுன்னாகம் சந்தி", 3, new Guid("30000000-0000-4000-8000-000000000001"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000011"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "A9 Road", 9.394000m, 80.400000m, "Kilinochchi Bus Stand", "කිලිනොච්චිය බස් නැවතුම්පොළ", "கிளிநொச்சி பேருந்து நிலையம்", 1, new Guid("30000000-0000-4000-8000-000000000002"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000021"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Station Road", 8.754200m, 80.498200m, "Vavuniya New Bus Stand", "වවුනියාව නව බස් නැවතුම්පොළ", "வவுனியா புதிய பேருந்து நிலையம்", 1, new Guid("30000000-0000-4000-8000-000000000003"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000051"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Galle Road", 6.874700m, 79.860600m, "Wellawatte (Savoy Cinema)", "වැල්ලවත්ත (සැවෝයි සිනමාහල)", "வெள்ளவத்தை (சவோய் சினிமா)", 1, new Guid("30000000-0000-4000-8000-000000000006"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000052"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "Private bus stand", 6.934500m, 79.854000m, "Pettah (Bastian Mawatha)", "පිටකොටුව (බස්තියන් මාවත)", "புறக்கோட்டை (பஸ்தியன் மாவத்தை)", 2, new Guid("30000000-0000-4000-8000-000000000006"), null, null },
                    { new Guid("35000000-0000-4000-8000-000000000053"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, true, false, "St. Lucia's Cathedral", 6.946000m, 79.861000m, "Kotahena", "කොටහේන", "கொட்டாஞ்சேனை", 3, new Guid("30000000-0000-4000-8000-000000000006"), null, null }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "Routes",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DistanceKm", "EstimatedDurationMinutes", "FromStopId", "IsActive", "IsDeleted", "Name", "Slug", "ToStopId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("31000000-0000-4000-8000-000000000001"), "JAF-CMB", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, 396m, 480, new Guid("30000000-0000-4000-8000-000000000001"), true, false, "Jaffna to Colombo (A9)", "jaffna-to-colombo", new Guid("30000000-0000-4000-8000-000000000006"), null, null },
                    { new Guid("31000000-0000-4000-8000-000000000002"), "CMB-JAF", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, 396m, 480, new Guid("30000000-0000-4000-8000-000000000006"), true, false, "Colombo to Jaffna (A9)", "colombo-to-jaffna", new Guid("30000000-0000-4000-8000-000000000001"), null, null }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "TransferRates",
                columns: new[] { "Id", "AirportStopId", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Destination", "DestinationStopId", "HasAirConditioning", "IsActive", "IsDeleted", "MaxPassengers", "OwnerId", "Price", "UpdatedAt", "UpdatedBy", "VehicleType" },
                values: new object[,]
                {
                    { new Guid("38000000-0000-4000-8000-000000000001"), new Guid("30000000-0000-4000-8000-000000000101"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Jaffna town", new Guid("30000000-0000-4000-8000-000000000001"), true, true, false, 8, new Guid("20000000-0000-4000-8000-000000000001"), 38000m, null, null, (byte)2 },
                    { new Guid("38000000-0000-4000-8000-000000000002"), new Guid("30000000-0000-4000-8000-000000000101"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Colombo city (Colombo 1-15)", new Guid("30000000-0000-4000-8000-000000000006"), true, true, false, 8, new Guid("20000000-0000-4000-8000-000000000001"), 9000m, null, null, (byte)2 },
                    { new Guid("38000000-0000-4000-8000-000000000003"), new Guid("30000000-0000-4000-8000-000000000102"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Jaffna town (within 5 km)", new Guid("30000000-0000-4000-8000-000000000001"), true, true, false, 8, new Guid("20000000-0000-4000-8000-000000000001"), 5500m, null, null, (byte)2 },
                    { new Guid("38000000-0000-4000-8000-000000000004"), new Guid("30000000-0000-4000-8000-000000000102"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", null, null, "Point Pedro", new Guid("30000000-0000-4000-8000-000000000007"), true, true, false, 8, new Guid("20000000-0000-4000-8000-000000000001"), 6500m, null, null, (byte)2 }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "RouteStops",
                columns: new[] { "RouteId", "Sequence", "AllowsDrop", "AllowsPickup", "DistanceFromStartKm", "MinutesFromStart", "StopId" },
                values: new object[,]
                {
                    { new Guid("31000000-0000-4000-8000-000000000001"), 1, false, true, 0m, 0, new Guid("30000000-0000-4000-8000-000000000001") },
                    { new Guid("31000000-0000-4000-8000-000000000001"), 2, true, true, 68m, 75, new Guid("30000000-0000-4000-8000-000000000002") },
                    { new Guid("31000000-0000-4000-8000-000000000001"), 3, true, true, 143m, 165, new Guid("30000000-0000-4000-8000-000000000003") },
                    { new Guid("31000000-0000-4000-8000-000000000001"), 4, true, true, 195m, 235, new Guid("30000000-0000-4000-8000-000000000004") },
                    { new Guid("31000000-0000-4000-8000-000000000001"), 5, true, true, 310m, 365, new Guid("30000000-0000-4000-8000-000000000005") },
                    { new Guid("31000000-0000-4000-8000-000000000001"), 6, true, false, 396m, 480, new Guid("30000000-0000-4000-8000-000000000006") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 1, false, true, 0m, 0, new Guid("30000000-0000-4000-8000-000000000006") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 2, true, true, 86m, 115, new Guid("30000000-0000-4000-8000-000000000005") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 3, true, true, 201m, 245, new Guid("30000000-0000-4000-8000-000000000004") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 4, true, true, 253m, 315, new Guid("30000000-0000-4000-8000-000000000003") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 5, true, true, 328m, 405, new Guid("30000000-0000-4000-8000-000000000002") },
                    { new Guid("31000000-0000-4000-8000-000000000002"), 6, true, false, 396m, 480, new Guid("30000000-0000-4000-8000-000000000001") }
                });

            migrationBuilder.InsertData(
                schema: "trip",
                table: "Schedules",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Days", "DefaultDriverId", "DeletedAt", "DeletedBy", "DepartureTimeLocal", "DurationMinutes", "HasAirConditioning", "IsActive", "IsDeleted", "OwnerId", "RouteId", "SeatLayoutId", "SeatPrice", "TripType", "UpdatedAt", "UpdatedBy", "ValidFrom", "ValidTo", "VehicleId" },
                values: new object[,]
                {
                    { new Guid("33000000-0000-4000-8000-000000000001"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", (byte)127, new Guid("20000000-0000-4000-8000-000000000101"), null, null, new TimeOnly(21, 30, 0), 480, true, true, false, new Guid("20000000-0000-4000-8000-000000000001"), new Guid("31000000-0000-4000-8000-000000000001"), new Guid("32000000-0000-4000-8000-000000000001"), 3200m, (byte)1, null, null, new DateOnly(2026, 12, 1), null, new Guid("20000000-0000-4000-8000-000000000201") },
                    { new Guid("33000000-0000-4000-8000-000000000002"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", (byte)127, new Guid("20000000-0000-4000-8000-000000000101"), null, null, new TimeOnly(21, 0, 0), 480, true, true, false, new Guid("20000000-0000-4000-8000-000000000001"), new Guid("31000000-0000-4000-8000-000000000002"), new Guid("32000000-0000-4000-8000-000000000001"), 3200m, (byte)1, null, null, new DateOnly(2026, 12, 1), null, new Guid("20000000-0000-4000-8000-000000000201") },
                    { new Guid("33000000-0000-4000-8000-000000000003"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", (byte)127, new Guid("20000000-0000-4000-8000-000000000101"), null, null, new TimeOnly(6, 0, 0), 420, true, true, false, new Guid("20000000-0000-4000-8000-000000000001"), new Guid("31000000-0000-4000-8000-000000000001"), new Guid("32000000-0000-4000-8000-000000000002"), 4500m, (byte)2, null, null, new DateOnly(2026, 12, 1), null, new Guid("20000000-0000-4000-8000-000000000202") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingFeeRules_IsDeleted",
                schema: "trip",
                table: "BookingFeeRules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFeeRules_TripType_EffectiveFrom",
                schema: "trip",
                table: "BookingFeeRules",
                columns: new[] { "TripType", "EffectiveFrom" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CancellationPolicies_IsDeleted",
                schema: "trip",
                table: "CancellationPolicies",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_InboxState_Delivered",
                schema: "messaging",
                table: "InboxState",
                column: "Delivered");

            migrationBuilder.CreateIndex(
                name: "IX_LayoutSeats_LayoutId_SeatNumber",
                schema: "trip",
                table: "LayoutSeats",
                columns: new[] { "LayoutId", "SeatNumber" },
                unique: true,
                filter: "[IsBookable] = 1");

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
                name: "IX_PickupPoints_IsDeleted",
                schema: "trip",
                table: "PickupPoints",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_PickupPoints_StopId_SortOrder",
                schema: "trip",
                table: "PickupPoints",
                columns: new[] { "StopId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_IsActive_ValidFrom_ValidTo",
                schema: "trip",
                table: "PricingRules",
                columns: new[] { "IsActive", "ValidFrom", "ValidTo" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_IsDeleted",
                schema: "trip",
                table: "PricingRules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Routes_Code",
                schema: "trip",
                table: "Routes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Routes_FromStopId_ToStopId",
                schema: "trip",
                table: "Routes",
                columns: new[] { "FromStopId", "ToStopId" });

            migrationBuilder.CreateIndex(
                name: "IX_Routes_IsDeleted",
                schema: "trip",
                table: "Routes",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Routes_Slug",
                schema: "trip",
                table: "Routes",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Routes_ToStopId",
                schema: "trip",
                table: "Routes",
                column: "ToStopId");

            migrationBuilder.CreateIndex(
                name: "IX_RouteStops_RouteId_StopId",
                schema: "trip",
                table: "RouteStops",
                columns: new[] { "RouteId", "StopId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RouteStops_StopId",
                schema: "trip",
                table: "RouteStops",
                column: "StopId");

            migrationBuilder.CreateIndex(
                name: "IX_Schedules_IsDeleted",
                schema: "trip",
                table: "Schedules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Schedules_OwnerId_IsActive",
                schema: "trip",
                table: "Schedules",
                columns: new[] { "OwnerId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Schedules_RouteId",
                schema: "trip",
                table: "Schedules",
                column: "RouteId");

            migrationBuilder.CreateIndex(
                name: "IX_Schedules_SeatLayoutId",
                schema: "trip",
                table: "Schedules",
                column: "SeatLayoutId");

            migrationBuilder.CreateIndex(
                name: "IX_SeatLayouts_IsDeleted",
                schema: "trip",
                table: "SeatLayouts",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SeatLayouts_OwnerId",
                schema: "trip",
                table: "SeatLayouts",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Stops_Code",
                schema: "trip",
                table: "Stops",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stops_IsDeleted",
                schema: "trip",
                table: "Stops",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRates_AirportStopId_IsActive",
                schema: "trip",
                table: "TransferRates",
                columns: new[] { "AirportStopId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_TransferRates_DestinationStopId",
                schema: "trip",
                table: "TransferRates",
                column: "DestinationStopId");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRates_IsDeleted",
                schema: "trip",
                table: "TransferRates",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRates_OwnerId",
                schema: "trip",
                table: "TransferRates",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_TripFares_FromStopId",
                schema: "trip",
                table: "TripFares",
                column: "FromStopId");

            migrationBuilder.CreateIndex(
                name: "IX_TripFares_ToStopId",
                schema: "trip",
                table: "TripFares",
                column: "ToStopId");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_DriverId_DepartureUtc",
                schema: "trip",
                table: "Trips",
                columns: new[] { "DriverId", "DepartureUtc" },
                filter: "[DriverId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_IsDeleted",
                schema: "trip",
                table: "Trips",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_OwnerId_DepartureUtc",
                schema: "trip",
                table: "Trips",
                columns: new[] { "OwnerId", "DepartureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_RouteId_ServiceDate_Status",
                schema: "trip",
                table: "Trips",
                columns: new[] { "RouteId", "ServiceDate", "Status" })
                .Annotation("SqlServer:Include", new[] { "DepartureUtc", "SeatPrice", "TripType" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_ScheduleId_ServiceDate",
                schema: "trip",
                table: "Trips",
                columns: new[] { "ScheduleId", "ServiceDate" },
                unique: true,
                filter: "[ScheduleId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_SeatLayoutId",
                schema: "trip",
                table: "Trips",
                column: "SeatLayoutId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingFeeRules",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "CancellationPolicyRules",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "LayoutSeats",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "OutboxMessage",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "PickupPoints",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "PricingRules",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "RouteStops",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "TransferRates",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "TripFares",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "CancellationPolicies",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "InboxState",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "OutboxState",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "Trips",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "Schedules",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "Routes",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "SeatLayouts",
                schema: "trip");

            migrationBuilder.DropTable(
                name: "Stops",
                schema: "trip");
        }
    }
}
