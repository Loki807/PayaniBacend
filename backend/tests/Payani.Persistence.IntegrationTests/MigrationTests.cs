using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Payani.Booking.Domain;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.DbMigrator;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Identity.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Payment.Domain;
using Payani.Payment.Infrastructure.Persistence;
using Payani.Trip.Infrastructure.Persistence;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Persistence.IntegrationTests;

public sealed class MigrationTests(DatabaseFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> DatabaseNames() => [.. DatabaseFixture.Databases.Select(database => database.Database)];

    [Theory]
    [MemberData(nameof(DatabaseNames))]
    public async Task Every_database_is_fully_migrated_and_its_model_matches_the_migrations(string database)
    {
        var contextType = DatabaseFixture.Databases.Single(entry => entry.Database == database).Context;
        await using var context = fixture.Create(contextType, database);

        (await context.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        context.Database.HasPendingModelChanges().ShouldBeFalse("run dotnet ef migrations add for this service");
    }

    [Theory]
    [MemberData(nameof(DatabaseNames))]
    public async Task Every_database_uses_the_UTF8_collation_and_snapshot_isolation(string database)
    {
        await using var connection = new SqlConnection(fixture.ConnectionString(database));
        await connection.OpenAsync(Ct);
        await using var command = new SqlCommand("SELECT collation_name, is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()", connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        (await reader.ReadAsync(Ct)).ShouldBeTrue();

        reader.GetString(0).ShouldBe("Latin1_General_100_CI_AS_SC_UTF8");
        reader.GetBoolean(1).ShouldBeTrue();
    }

    [Fact]
    public async Task Seed_data_is_loaded()
    {
        await using var identity = fixture.Create<IdentityDbContext>("IdentityDb");
        await using var fleet = fixture.Create<FleetDbContext>("FleetDb");
        await using var trip = fixture.Create<TripDbContext>("TripDb");
        await using var booking = fixture.Create<BookingDbContext>("BookingDb");
        await using var payment = fixture.Create<PaymentDbContext>("PaymentDb");
        await using var notify = fixture.Create<NotificationDbContext>("NotifyDb");

        (await identity.Users.CountAsync(Ct)).ShouldBe(DemoData.Phones.All.Count);
        (await fleet.Vehicles.CountAsync(Ct)).ShouldBe(3);
        (await trip.Stops.CountAsync(Ct)).ShouldBe(12);
        (await trip.Schedules.CountAsync(Ct)).ShouldBe(3);
        (await booking.PromoCodes.SingleAsync(Ct)).Code.ShouldBe("WELCOME10");
        (await payment.CommissionRates.SingleAsync(Ct)).Percent.ShouldBe(10m);
        (await payment.Settings.SingleAsync(Ct)).CashEnabled.ShouldBeTrue();
        (await notify.Templates.CountAsync(Ct)).ShouldBe(21);
    }

    [Fact]
    public async Task Tamil_and_Sinhala_text_round_trips()
    {
        await using var trip = fixture.Create<TripDbContext>("TripDb");

        var jaffna = await trip.Stops.SingleAsync(stop => stop.NameEn == "Jaffna", Ct);

        jaffna.NameTa.ShouldBe("யாழ்ப்பாணம்");
        jaffna.NameSi.ShouldBe("යාපනය");
    }

    [Fact]
    public async Task Demo_trips_and_their_seat_inventory_are_created_once()
    {
        await using var trip = fixture.Create<TripDbContext>("TripDb");
        await using var booking = fixture.Create<BookingDbContext>("BookingDb");
        var seeder = new DemoTripSeeder(trip, booking, TimeProvider.System);

        var first = await seeder.SeedAsync(7, Ct);
        var second = await seeder.SeedAsync(7, Ct);

        first.Trips.ShouldBe(21);
        first.Inventory.ShouldBe(21);
        second.ShouldBe((0, 0));
        var inventory = await booking.TripInventory.FirstAsync(Ct);
        var source = await trip.Trips.SingleAsync(candidate => candidate.Id == inventory.Id, Ct);
        inventory.TotalSeats.ShouldBe(source.TotalSeats);
        inventory.SeatPrice.ShouldBe(source.SeatPrice);
    }

    [Fact]
    public async Task The_database_refuses_to_sell_the_same_seat_twice()
    {
        var tripId = Guid.NewGuid();

        await using (var first = fixture.Create<BookingDbContext>("BookingDb"))
        {
            first.Bookings.Add(NewBooking(tripId, "B7"));
            await first.SaveChangesAsync(Ct);
        }

        await using var second = fixture.Create<BookingDbContext>("BookingDb");
        second.Bookings.Add(NewBooking(tripId, "B7"));
        var exception = await Should.ThrowAsync<DbUpdateException>(() => second.SaveChangesAsync(Ct));
        exception.InnerException!.Message.ShouldContain("UX_BookedSeats_Trip_Seat_Active");
    }

    [Fact]
    public async Task A_cancelled_seat_can_be_sold_again()
    {
        var tripId = Guid.NewGuid();
        await using (var first = fixture.Create<BookingDbContext>("BookingDb"))
        {
            var cancelled = NewBooking(tripId, "C3");
            first.Bookings.Add(cancelled);
            await first.SaveChangesAsync(Ct);
            cancelled.Expire();
            await first.SaveChangesAsync(Ct);
        }

        await using var second = fixture.Create<BookingDbContext>("BookingDb");
        second.Bookings.Add(NewBooking(tripId, "C3"));
        await second.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task A_PayHere_notification_is_stored_only_once()
    {
        await using var payment = fixture.Create<PaymentDbContext>("PaymentDb");
        var orderId = $"PY-{Guid.NewGuid():N}"[..14];
        payment.Notifications.Add(new PaymentNotification("payhere", orderId, "320027150", 2, 5100m, "LKR", true, "{}", DateTime.UtcNow));
        await payment.SaveChangesAsync(Ct);

        await using var again = fixture.Create<PaymentDbContext>("PaymentDb");
        again.Notifications.Add(new PaymentNotification("payhere", orderId, "320027150", 2, 5100m, "LKR", true, "{}", DateTime.UtcNow));

        await Should.ThrowAsync<DbUpdateException>(() => again.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Deleted_rows_are_hidden_and_audited()
    {
        await using var identity = fixture.Create<IdentityDbContext>("IdentityDb");
        var user = Payani.Identity.Domain.Users.User.Register($"+9471{Random.Shared.Next(1000000, 9999999)}", "en", DateTime.UtcNow);
        identity.Users.Add(user);
        await identity.SaveChangesAsync(Ct);

        identity.Users.Remove(user);
        await identity.SaveChangesAsync(Ct);

        await using var fresh = fixture.Create<IdentityDbContext>("IdentityDb");
        (await fresh.Users.AnyAsync(existing => existing.Id == user.Id, Ct)).ShouldBeFalse();
        var deleted = await fresh.Users.IgnoreQueryFilters().SingleAsync(existing => existing.Id == user.Id, Ct);
        deleted.IsDeleted.ShouldBeTrue();
        deleted.DeletedAt.ShouldNotBeNull();
        deleted.CreatedAt.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
    }

    private static BookingEntity NewBooking(Guid tripId, string seat) => BookingEntity.CreatePending(
        tripId, DemoData.Fleet.Owner, Guid.NewGuid(), TripType.Bus, DateTime.UtcNow.AddDays(1), PaymentMethod.PayHere,
        new BookingContact("Test Customer", "+94771234567", null, false, "en"),
        [new PassengerSeat("Test Customer", "+94771234567", PassengerGender.Unspecified, seat)],
        2500m, 50m, Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
}
