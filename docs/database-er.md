# Payani database diagrams

Generated from the EF Core model by `dotnet run --project src/Tools/Payani.DbMigrator -- --write-er-docs`
(run from `backend/`). Do not edit by hand. The design notes are in [database.md](database.md).

To keep the diagrams readable they leave out the audit columns (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`,
`IsDeleted`, `DeletedAt`, `DeletedBy`), the `RowVersion` concurrency column, and the MassTransit outbox tables
(`InboxState`, `OutboxState`, `OutboxMessage`) that every database has in its `messaging` schema.
PK = primary key, FK = foreign key, UK = unique, "null" = nullable column.

## IdentityDb (Identity service, schema `identity`)

```mermaid
erDiagram
    AuditLog {
        uniqueidentifier Id PK
        varchar_60 Action
        varchar_16 ActorPhone "null"
        uniqueidentifier ActorUserId "null"
        nvarchar_4000 Details "null"
        varchar_64 EntityId
        varchar_60 EntityType
        varchar_45 IpAddress "null"
        datetime2 OccurredAt
        varchar_30 Service
    }
    OtpChallenges {
        uniqueidentifier Id PK
        int Attempts
        char_64 CodeHash
        datetime2 ConsumedAt "null"
        datetime2 ExpiresAt
        int MaxAttempts
        varchar_16 PhoneNumber
        varchar_45 RequestIp "null"
        char_32 Salt
    }
    RefreshTokens {
        uniqueidentifier Id PK
        varchar_45 CreatedByIp "null"
        nvarchar_100 DeviceName "null"
        datetime2 ExpiresAt
        uniqueidentifier FamilyId
        uniqueidentifier ReplacedByTokenId "null"
        datetime2 RevokedAt "null"
        varchar_50 RevokedReason "null"
        char_64 TokenHash UK
        uniqueidentifier UserId FK
    }
    SavedPassengers {
        uniqueidentifier Id PK
        nvarchar_100 FullName
        tinyint Gender
        varchar_20 IdentityNumber "null"
        bit IsDefault
        varchar_16 PhoneNumber
        uniqueidentifier UserId FK
    }
    UserRoles {
        uniqueidentifier UserId PK,FK
        varchar_20 Role PK
        datetime2 AssignedAt
        nvarchar_64 AssignedBy "null"
    }
    Users {
        uniqueidentifier Id PK
        nvarchar_300 BlockedReason "null"
        uniqueidentifier DriverId "null"
        varchar_200 Email "null"
        nvarchar_100 FullName "null"
        varchar_2 LanguageCode
        datetime2 LastLoginAt "null"
        uniqueidentifier OwnerId "null"
        varchar_16 PhoneNumber UK
        tinyint Status
    }
    Users ||--o{ RefreshTokens : "UserId"
    Users ||--o{ SavedPassengers : "UserId"
    Users ||--o{ UserRoles : "UserId"
```

## FleetDb (Fleet service, schema `fleet`)

```mermaid
erDiagram
    Documents {
        uniqueidentifier Id PK
        varchar_100 ContentType
        nvarchar_40 DocumentNumber "null"
        tinyint DocumentType
        date ExpiresOn "null"
        nvarchar_200 FileName
        uniqueidentifier OwnerId FK
        nvarchar_500 RejectionReason "null"
        datetime2 ReviewedAt "null"
        uniqueidentifier ReviewedBy "null"
        bigint SizeBytes
        tinyint Status
        nvarchar_400 StoragePath
        tinyint Subject
        uniqueidentifier SubjectId
    }
    Drivers {
        uniqueidentifier Id PK
        nvarchar_100 FullName
        bit IsActive
        date LicenceExpiresOn
        varchar_20 LicenceNumber
        varchar_12 NicNumber
        uniqueidentifier OwnerId FK
        varchar_16 PhoneNumber
        nvarchar_500 ReviewNote "null"
        datetime2 ReviewedAt "null"
        uniqueidentifier ReviewedBy "null"
        tinyint Status
        uniqueidentifier UserId "null"
    }
    Owners {
        uniqueidentifier Id PK
        nvarchar_300 Address
        nvarchar_100 BankAccountName "null"
        varchar_30 BankAccountNumber "null"
        nvarchar_100 BankBranch "null"
        nvarchar_100 BankName "null"
        nvarchar_150 BusinessName
        varchar_30 BusinessRegistrationNumber "null"
        nvarchar_60 City
        nvarchar_100 ContactName
        varchar_200 Email "null"
        varchar_12 NicNumber
        tinyint OwnerType
        varchar_16 PhoneNumber
        nvarchar_500 ReviewNote "null"
        datetime2 ReviewedAt "null"
        uniqueidentifier ReviewedBy "null"
        tinyint Status
        uniqueidentifier UserId UK
    }
    Vehicles {
        uniqueidentifier Id PK
        uniqueidentifier DefaultSeatLayoutId "null"
        nvarchar_300 Features "null"
        bit HasAirConditioning
        nvarchar_50 Make
        nvarchar_50 Model
        uniqueidentifier OwnerId FK
        varchar_20 RegistrationNumber UK
        nvarchar_500 ReviewNote "null"
        datetime2 ReviewedAt "null"
        uniqueidentifier ReviewedBy "null"
        varchar_30 RoutePermitNumber "null"
        int SeatCount
        tinyint Status
        tinyint VehicleType
        int YearOfManufacture
    }
    Owners ||--o{ Documents : "OwnerId"
    Owners ||--o{ Drivers : "OwnerId"
    Owners ||--o{ Vehicles : "OwnerId"
```

## TripDb (Trip service, schema `trip`)

```mermaid
erDiagram
    BookingFeeRules {
        uniqueidentifier Id PK
        date EffectiveFrom
        decimal_12_2 FeePerSeat
        tinyint TripType "null"
    }
    CancellationPolicies {
        uniqueidentifier Id PK
        bit IsDefault
        nvarchar_100 Name
        tinyint TripType "null"
    }
    CancellationPolicyRules {
        uniqueidentifier PolicyId PK,FK
        int MinHoursBeforeDeparture PK
        decimal_5_2 RefundPercent
    }
    FleetDrivers {
        uniqueidentifier DriverId PK
        nvarchar_120 FullName
        uniqueidentifier OwnerId
        varchar_20 PhoneNumber
    }
    FleetVehicles {
        uniqueidentifier VehicleId PK
        bit HasAirConditioning
        bit IsActive
        uniqueidentifier OwnerId
        nvarchar_20 RegistrationNumber
        int SeatCount
        tinyint VehicleType
    }
    LayoutSeats {
        uniqueidentifier LayoutId PK,FK
        int Deck PK
        int Row PK
        int Column PK
        bit IsBookable
        bit IsWindow
        bit LadiesOnly
        varchar_10 SeatNumber
        tinyint SeatType
    }
    Operators {
        uniqueidentifier OwnerId PK
        nvarchar_150 BusinessName
        bit IsActive
    }
    PickupPoints {
        uniqueidentifier Id PK
        bit IsActive
        nvarchar_200 Landmark "null"
        decimal_9_6 Latitude
        decimal_9_6 Longitude
        nvarchar_120 NameEn
        nvarchar_120 NameSi
        nvarchar_120 NameTa
        int SortOrder
        uniqueidentifier StopId FK
    }
    PricingRules {
        uniqueidentifier Id PK
        tinyint AdjustmentType
        tinyint Days
        bit IsActive
        nvarchar_100 Name
        int Priority
        uniqueidentifier RouteId "null"
        tinyint TripType "null"
        date ValidFrom
        date ValidTo
        decimal_12_2 Value
    }
    RouteStops {
        uniqueidentifier RouteId PK,FK
        int Sequence PK
        bit AllowsDrop
        bit AllowsPickup
        decimal_7_1 DistanceFromStartKm
        int MinutesFromStart
        uniqueidentifier StopId FK
    }
    Routes {
        uniqueidentifier Id PK
        varchar_20 Code UK
        decimal_7_1 DistanceKm
        int EstimatedDurationMinutes
        uniqueidentifier FromStopId FK
        bit IsActive
        nvarchar_120 Name
        varchar_80 Slug UK
        uniqueidentifier ToStopId FK
    }
    Schedules {
        uniqueidentifier Id PK
        tinyint Days
        uniqueidentifier DefaultDriverId "null"
        time DepartureTimeLocal
        int DurationMinutes
        bit HasAirConditioning
        bit IsActive
        uniqueidentifier OwnerId
        uniqueidentifier RouteId FK
        uniqueidentifier SeatLayoutId FK
        decimal_12_2 SeatPrice
        tinyint TripType
        date ValidFrom
        date ValidTo "null"
        uniqueidentifier VehicleId
    }
    SeatLayouts {
        uniqueidentifier Id PK
        int Columns
        int Decks
        nvarchar_80 Name
        uniqueidentifier OwnerId "null"
        int Rows
        int SeatCount
        tinyint VehicleType
    }
    Stops {
        uniqueidentifier Id PK
        char_3 AirportCode "null"
        varchar_10 Code UK
        nvarchar_60 District
        bit IsActive
        decimal_9_6 Latitude
        decimal_9_6 Longitude
        nvarchar_120 NameEn
        nvarchar_120 NameSi
        nvarchar_120 NameTa
        tinyint StopType
    }
    TransferRates {
        uniqueidentifier Id PK
        uniqueidentifier AirportStopId FK
        nvarchar_120 Destination
        uniqueidentifier DestinationStopId FK "null"
        bit HasAirConditioning
        bit IsActive
        int MaxPassengers
        uniqueidentifier OwnerId
        decimal_12_2 Price
        tinyint VehicleType
    }
    TripFares {
        uniqueidentifier TripId PK,FK
        uniqueidentifier FromStopId PK,FK
        uniqueidentifier ToStopId PK,FK
        decimal_12_2 Price
    }
    Trips {
        uniqueidentifier Id PK
        datetime2 ArrivalUtc
        nvarchar_300 CancellationReason "null"
        char_3 Currency
        datetime2 DepartureUtc
        uniqueidentifier DriverId "null"
        bit HasAirConditioning
        nvarchar_500 Notes "null"
        uniqueidentifier OwnerId
        uniqueidentifier RouteId FK
        uniqueidentifier ScheduleId FK "null"
        uniqueidentifier SeatLayoutId FK
        decimal_12_2 SeatPrice
        date ServiceDate
        tinyint Status
        int TotalSeats
        tinyint TripType
        uniqueidentifier VehicleId
        tinyint VehicleType
    }
    CancellationPolicies ||--o{ CancellationPolicyRules : "PolicyId"
    SeatLayouts ||--o{ LayoutSeats : "LayoutId"
    Stops ||--o{ PickupPoints : "StopId"
    Routes ||--o{ RouteStops : "RouteId"
    Stops ||--o{ RouteStops : "StopId"
    Stops ||--o{ Routes : "FromStopId"
    Stops ||--o{ Routes : "ToStopId"
    Routes ||--o{ Schedules : "RouteId"
    SeatLayouts ||--o{ Schedules : "SeatLayoutId"
    Stops ||--o{ TransferRates : "AirportStopId"
    Stops |o--o{ TransferRates : "DestinationStopId"
    Stops ||--o{ TripFares : "FromStopId"
    Stops ||--o{ TripFares : "ToStopId"
    Trips ||--o{ TripFares : "TripId"
    Routes ||--o{ Trips : "RouteId"
    Schedules |o--o{ Trips : "ScheduleId"
    SeatLayouts ||--o{ Trips : "SeatLayoutId"
```

## BookingDb (Booking service, schema `booking`)

```mermaid
erDiagram
    BookedSeats {
        uniqueidentifier Id PK
        uniqueidentifier BookingId FK
        bit IsActive
        datetime2 ReleasedAt "null"
        varchar_10 SeatNumber
        uniqueidentifier TripId
    }
    BookingPassengers {
        uniqueidentifier Id PK
        datetime2 BoardedAt "null"
        uniqueidentifier BookingId FK
        nvarchar_100 FullName
        tinyint Gender
        varchar_20 IdentityNumber "null"
        varchar_16 PhoneNumber
        varchar_10 SeatNumber "null"
        tinyint Status
    }
    Bookings {
        uniqueidentifier Id PK
        datetime2 ArrivalUtc "null"
        decimal_12_2 BookingFee
        nvarchar_300 CancellationReason "null"
        datetime2 CancelledAt "null"
        uniqueidentifier CancelledBy "null"
        datetime2 ConfirmedAt "null"
        varchar_200 ContactEmail "null"
        nvarchar_100 ContactName
        varchar_16 ContactPhone
        char_3 Currency
        datetime2 DepartureUtc
        decimal_12_2 DiscountAmount
        uniqueidentifier DropPointId "null"
        nvarchar_100 DropPointName "null"
        varchar_10 FlightNumber "null"
        uniqueidentifier FromStopId "null"
        nvarchar_60 FromStopName "null"
        uniqueidentifier HireRequestId "null"
        datetime2 HoldExpiresAt "null"
        uniqueidentifier HoldId "null"
        bit IsForSomeoneElse
        varchar_2 LanguageCode
        nvarchar_100 OperatorName "null"
        uniqueidentifier OwnerId
        uniqueidentifier PayerUserId
        tinyint PaymentMethod
        tinyint PaymentState
        nvarchar_300 PickupAddress "null"
        uniqueidentifier PickupPointId "null"
        nvarchar_100 PickupPointName "null"
        varchar_30 PromoCode "null"
        varchar_11 Reference UK
        decimal_12_2 RefundAmount
        varchar_200 RefundTerms
        uniqueidentifier RouteId "null"
        nvarchar_100 RouteName "null"
        decimal_12_2 SeatSubtotal
        tinyint Status
        uniqueidentifier ToStopId "null"
        nvarchar_60 ToStopName "null"
        decimal_12_2 TotalAmount
        uniqueidentifier TripId
        tinyint TripType
    }
    HireQuotes {
        uniqueidentifier Id PK
        char_3 Currency
        uniqueidentifier HireRequestId FK
        bit IsFixedPrice
        nvarchar_500 Message "null"
        nvarchar_100 OperatorName
        uniqueidentifier OwnerId
        decimal_12_2 Price
        tinyint Status
        datetime2 ValidUntil
        nvarchar_100 VehicleDescription "null"
        uniqueidentifier VehicleId "null"
    }
    HireRequests {
        uniqueidentifier Id PK
        uniqueidentifier AcceptedQuoteId "null"
        uniqueidentifier AirportStopId "null"
        uniqueidentifier BookingId "null"
        nvarchar_100 ContactName
        varchar_16 ContactPhone
        uniqueidentifier CustomerUserId
        tinyint Direction
        nvarchar_300 DropAddress
        datetime2 ExpiresAt
        varchar_10 FlightNumber "null"
        int LuggageCount
        bit NeedsAirConditioning
        nvarchar_500 Notes "null"
        int PassengerCount
        nvarchar_300 PickupAddress
        datetime2 PickupAtUtc
        decimal_9_6 PickupLatitude "null"
        decimal_9_6 PickupLongitude "null"
        tinyint Status
        tinyint TripType
        tinyint VehicleType
    }
    PromoCodes {
        uniqueidentifier Id PK
        varchar_30 Code UK
        nvarchar_200 Description
        tinyint DiscountType
        bit IsActive
        decimal_12_2 MaxDiscount "null"
        decimal_12_2 MinOrderAmount "null"
        int PerUserLimit
        uniqueidentifier RouteId "null"
        tinyint TripType "null"
        int UsageLimit "null"
        int UsedCount
        datetime2 ValidFrom
        datetime2 ValidTo
        decimal_12_2 Value
    }
    PromoRedemptions {
        uniqueidentifier Id PK
        uniqueidentifier BookingId UK
        decimal_12_2 DiscountAmount
        uniqueidentifier PromoCodeId FK
        datetime2 RedeemedAt
        uniqueidentifier UserId
    }
    Reviews {
        uniqueidentifier Id PK
        uniqueidentifier BookingId UK
        nvarchar_1000 Comment "null"
        uniqueidentifier OwnerId
        nvarchar_1000 OwnerReply "null"
        int Rating
        tinyint Status
        uniqueidentifier TripId
        uniqueidentifier UserId
    }
    Settings {
        int Id PK
        bit CashEnabled
        decimal_12_2 CashLimitPerBooking
        bit PayHereEnabled
    }
    SupportTickets {
        uniqueidentifier Id PK
        uniqueidentifier AssignedToUserId "null"
        uniqueidentifier BookingId "null"
        tinyint Category
        nvarchar_4000 Message
        tinyint Priority
        varchar_20 Reference UK
        nvarchar_2000 Resolution "null"
        datetime2 ResolvedAt "null"
        tinyint Status
        nvarchar_150 Subject
        uniqueidentifier UserId
    }
    Tickets {
        uniqueidentifier Id PK
        uniqueidentifier BookingId FK
        char_24 Code UK
        bit IsVoid
        datetime2 IssuedAt
        uniqueidentifier PassengerId FK,UK
        datetime2 ScannedAt "null"
        uniqueidentifier ScannedByDriverId "null"
        uniqueidentifier TripId
    }
    TripInventory {
        uniqueidentifier Id PK
        int BookedSeats
        char_3 Currency
        datetime2 DepartureUtc
        nvarchar_60 FromCity
        uniqueidentifier OwnerId
        uniqueidentifier RouteId
        decimal_12_2 SeatPrice
        tinyint Status
        nvarchar_60 ToCity
        int TotalSeats
        tinyint TripType
    }
    Bookings ||--o{ BookedSeats : "BookingId"
    Bookings ||--o{ BookingPassengers : "BookingId"
    HireRequests ||--o{ HireQuotes : "HireRequestId"
    PromoCodes ||--o{ PromoRedemptions : "PromoCodeId"
    BookingPassengers ||--o| Tickets : "PassengerId"
    Bookings ||--o{ Tickets : "BookingId"
```

## PaymentDb (Payment service, schema `payment`)

```mermaid
erDiagram
    BookingCharges {
        uniqueidentifier Id PK
        int Attempts
        decimal_12_2 BookingFee
        datetime2 CancelledAt "null"
        bit CashCollected
        decimal_12_2 CommissionAmount
        decimal_5_2 CommissionPercent "null"
        datetime2 ConfirmedAt "null"
        varchar_200 ContactEmail "null"
        nvarchar_100 ContactName
        varchar_16 ContactPhone
        char_3 Currency
        datetime2 DepartureUtc
        decimal_12_2 DiscountAmount
        datetime2 HoldExpiresAt "null"
        char_2 LanguageCode
        uniqueidentifier OwnerId
        uniqueidentifier PaidByPaymentId "null"
        uniqueidentifier PayerUserId
        tinyint PaymentMethod
        bit PostedToLedger
        varchar_11 Reference UK
        decimal_12_2 RefundedAmount
        int SeatCount
        decimal_12_2 SeatSubtotal
        tinyint Status
        decimal_12_2 TotalAmount
        uniqueidentifier TripId
        tinyint TripType
    }
    CommissionRates {
        uniqueidentifier Id PK
        date EffectiveFrom
        date EffectiveTo "null"
        nvarchar_300 Notes "null"
        uniqueidentifier OwnerId "null"
        decimal_5_2 Percent
        tinyint TripType "null"
    }
    OwnerLedger {
        uniqueidentifier Id PK
        decimal_12_2 Amount
        uniqueidentifier BookingId "null"
        char_3 Currency
        nvarchar_200 Description
        tinyint EntryType
        datetime2 OccurredAt
        uniqueidentifier OwnerId
        uniqueidentifier PaymentId "null"
        uniqueidentifier PayoutId FK "null"
        uniqueidentifier TripId "null"
    }
    OwnerPayees {
        uniqueidentifier OwnerId PK
        nvarchar_100 AccountName "null"
        varchar_30 AccountNumber "null"
        nvarchar_100 BankName "null"
        nvarchar_100 BranchName "null"
        nvarchar_150 BusinessName
        varchar_16 PhoneNumber
    }
    PaymentNotifications {
        uniqueidentifier Id PK
        decimal_12_2 Amount "null"
        char_3 Currency "null"
        varchar_100 IdempotencyKey UK
        varchar_20 OrderId
        nvarchar_4000 Payload
        datetime2 ProcessedAt "null"
        nvarchar_1000 ProcessingError "null"
        varchar_20 Provider
        varchar_40 ProviderPaymentId "null"
        datetime2 ReceivedAt
        bit SignatureValid
        int StatusCode
    }
    PaymentSettings {
        int Id PK
        bit CashEnabled
        decimal_12_2 CashLimitPerBooking
        bit PayHereEnabled
    }
    Payments {
        uniqueidentifier Id PK
        decimal_12_2 Amount
        uniqueidentifier BookingId
        varchar_11 BookingReference
        varchar_20 CardMasked "null"
        datetime2 CompletedAt "null"
        char_3 Currency
        tinyint Method
        varchar_20 OrderId UK
        uniqueidentifier OwnerId
        uniqueidentifier PayerUserId
        varchar_20 Provider
        varchar_20 ProviderMethod "null"
        varchar_40 ProviderPaymentId "null"
        decimal_12_2 RefundedAmount
        tinyint Status
        nvarchar_300 StatusMessage "null"
    }
    Payouts {
        uniqueidentifier Id PK
        datetime2 ApprovedAt "null"
        uniqueidentifier ApprovedBy "null"
        nvarchar_60 BankReference "null"
        decimal_12_2 CashCollectedAmount
        decimal_12_2 CommissionAmount
        char_3 Currency
        decimal_12_2 FareAmount
        decimal_12_2 NetAmount
        nvarchar_500 Notes "null"
        uniqueidentifier OwnerId
        datetime2 PaidAt "null"
        date PeriodEnd
        date PeriodStart
        decimal_12_2 RefundAmount
        tinyint Status
    }
    Refunds {
        uniqueidentifier Id PK
        decimal_12_2 Amount
        int Attempts
        uniqueidentifier BookingId
        char_3 Currency
        nvarchar_500 FailureReason "null"
        uniqueidentifier PaymentId FK
        datetime2 ProcessedAt "null"
        varchar_40 ProviderRefundId "null"
        nvarchar_300 Reason
        uniqueidentifier RequestedBy "null"
        tinyint Status
    }
    Payouts |o--o{ OwnerLedger : "PayoutId"
    Payments ||--o{ Refunds : "PaymentId"
```

## TrackingDb (Tracking service, schema `tracking`)

```mermaid
erDiagram
    LocationPoints {
        bigint Id PK
        decimal_7_1 AccuracyMeters "null"
        uniqueidentifier DriverId
        decimal_5_1 Heading "null"
        decimal_9_6 Latitude
        decimal_9_6 Longitude
        datetime2 ReceivedAt
        datetime2 RecordedAt
        decimal_5_1 SpeedKmh "null"
        uniqueidentifier TripId
    }
    TripTracking {
        uniqueidentifier Id PK
        datetime2 CompletedAt "null"
        uniqueidentifier DriverId "null"
        decimal_5_1 LastHeading "null"
        decimal_9_6 LastLatitude "null"
        decimal_9_6 LastLongitude "null"
        datetime2 LastPositionAt "null"
        decimal_5_1 LastSpeedKmh "null"
        uniqueidentifier OwnerId
        datetime2 ScheduledDepartureUtc
        datetime2 StartedAt "null"
        tinyint Status
        uniqueidentifier TripId UK
        uniqueidentifier VehicleId "null"
    }
```

## NotifyDb (Notification service, schema `notify`)

```mermaid
erDiagram
    AudienceMembers {
        uniqueidentifier Id PK
        bit IsCustomer
        bit IsDriver
        bit IsOwner
        tinyint Language
        uniqueidentifier OwnerId "null"
        varchar_20 PhoneNumber UK
        uniqueidentifier UserId "null"
    }
    BookingContacts {
        uniqueidentifier Id PK
        datetime2 ConfirmedAt
        nvarchar_256 ContactEmail "null"
        nvarchar_150 ContactName
        varchar_20 ContactPhone
        datetime2 DepartureUtc
        nvarchar_150 FromName
        bit IsCancelled
        tinyint Language
        uniqueidentifier PayerUserId
        varchar_20 Reference
        datetime2 RemindedAt "null"
        uniqueidentifier RouteId "null"
        nvarchar_200 Seats
        nvarchar_150 ToName
        uniqueidentifier TripId
    }
    Campaigns {
        uniqueidentifier Id PK
        tinyint Audience
        nvarchar_1000 BodyEn
        nvarchar_1000 BodySi
        nvarchar_1000 BodyTa
        tinyint Channel
        datetime2 CompletedAt "null"
        int FailedCount
        nvarchar_120 Name
        int RecipientCount
        uniqueidentifier RouteId "null"
        datetime2 ScheduledAt "null"
        int SentCount
        tinyint Status
        nvarchar_150 TitleEn
        nvarchar_150 TitleSi
        nvarchar_150 TitleTa
    }
    DeviceTokens {
        uniqueidentifier Id PK
        varchar_20 AppName
        bit IsActive
        tinyint Language
        datetime2 LastSeenAt
        tinyint Platform
        varchar_200 Token UK
        uniqueidentifier UserId
    }
    Messages {
        uniqueidentifier Id PK
        int Attempts
        nvarchar_2000 Body
        uniqueidentifier CampaignId FK "null"
        tinyint Channel
        varchar_64 CorrelationId "null"
        nvarchar_1000 Error "null"
        tinyint Language
        varchar_100 ProviderMessageId "null"
        nvarchar_256 Recipient
        datetime2 SentAt "null"
        tinyint Status
        nvarchar_150 Subject "null"
        varchar_60 TemplateKey "null"
        uniqueidentifier UserId "null"
    }
    Templates {
        uniqueidentifier Id PK
        nvarchar_2000 Body
        tinyint Channel
        bit IsActive
        varchar_60 Key
        tinyint Language
        nvarchar_150 Subject "null"
    }
    Campaigns |o--o{ Messages : "CampaignId"
```

## ReportDb (Reporting service, schema `report`)

```mermaid
erDiagram
    BookingFacts {
        uniqueidentifier Id PK
        datetime2 BookedAt
        date BookedDate
        decimal_12_2 BookingFee
        datetime2 CancelledAt "null"
        decimal_12_2 Commission
        decimal_12_2 Discount
        decimal_12_2 FareAmount
        bit IsCancelled
        nvarchar_100 OperatorName "null"
        uniqueidentifier OwnerId
        tinyint PaymentMethod
        decimal_12_2 PlatformRevenue
        varchar_11 Reference UK
        decimal_12_2 RefundAmount
        uniqueidentifier RouteId "null"
        nvarchar_100 RouteName "null"
        int SeatCount
        date TravelDate
        uniqueidentifier TripId
        tinyint TripType
    }
    DailySales {
        uniqueidentifier Id PK
        decimal_14_2 BookingFees
        int Bookings
        datetime2 CalculatedAt
        int Cancellations
        decimal_14_2 CashAmount
        decimal_14_2 Commission
        date Date
        decimal_14_2 Discounts
        decimal_14_2 GrossFare
        decimal_14_2 OnlineAmount
        uniqueidentifier OwnerId
        decimal_14_2 PlatformRevenue
        decimal_14_2 Refunds
        int Seats
        tinyint TripType
    }
    PendingCommissions {
        uniqueidentifier BookingId PK
        decimal_12_2 Amount
        datetime2 ReceivedAt
    }
    Routes {
        uniqueidentifier RouteId PK
        nvarchar_60 FromCity
        nvarchar_60 ToCity
    }
```
