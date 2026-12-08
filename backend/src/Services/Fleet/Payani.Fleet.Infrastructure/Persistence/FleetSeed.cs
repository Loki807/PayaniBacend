using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Infrastructure.Persistence;

/// <summary>Demo owner "Yarl Express" (Jaffna) with an approved driver, a 49-seat AC bus, a 14-seat shared van and an 8-seat private van.</summary>
internal static class FleetSeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Owner>().HasData(new
        {
            Id = DemoData.Fleet.Owner,
            UserId = DemoData.Users.Owner,
            OwnerType = OwnerType.Company,
            BusinessName = "Yarl Express",
            ContactName = "Demo Owner",
            PhoneNumber = DemoData.Phones.Owner,
            Email = "owner@demo.payani.lk",
            NicNumber = "198512345678",
            BusinessRegistrationNumber = "PV 00012345",
            Address = "No. 10, Hospital Road",
            City = "Jaffna",
            Status = ReviewStatus.Approved,
            ReviewedBy = (Guid?)DemoData.Users.SuperAdmin,
            ReviewedAt = (DateTime?)SeededAt,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });

        modelBuilder.Entity<Owner>().OwnsOne(owner => owner.BankAccount).HasData(new
        {
            OwnerId = DemoData.Fleet.Owner,
            BankName = "Bank of Ceylon",
            BranchName = "Jaffna",
            AccountName = "Yarl Express (Pvt) Ltd",
            AccountNumber = "0000123456",
        });

        modelBuilder.Entity<Driver>().HasData(new
        {
            Id = DemoData.Fleet.Driver,
            OwnerId = DemoData.Fleet.Owner,
            UserId = (Guid?)DemoData.Users.Driver,
            FullName = "Demo Driver",
            PhoneNumber = DemoData.Phones.Driver,
            NicNumber = "199023456789",
            LicenceNumber = "B1234567",
            LicenceExpiresOn = new DateOnly(2030, 6, 30),
            IsActive = true,
            Status = ReviewStatus.Approved,
            ReviewedBy = (Guid?)DemoData.Users.SuperAdmin,
            ReviewedAt = (DateTime?)SeededAt,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });

        modelBuilder.Entity<Vehicle>().HasData(
            Vehicle(DemoData.Fleet.Bus, "NP ND-1234", VehicleType.Bus, "Ashok Leyland", "Viking", 2019, 49, "reclining-seats,usb-charging", "RP/NP/2026/0012", DemoData.Trip.LayoutBus49),
            Vehicle(DemoData.Fleet.SharedVan, "NP PH-5678", VehicleType.Van, "Toyota", "KDH High Roof", 2018, 14, "usb-charging", "RP/NP/2026/0045", DemoData.Trip.LayoutVan14),
            Vehicle(DemoData.Fleet.PrivateVan, "NP PJ-9012", VehicleType.Van, "Toyota", "Hiace", 2020, 8, "luggage-rack", null, null));
    }

    private static object Vehicle(Guid id, string plate, VehicleType type, string make, string model, int year, int seats, string features, string? permit, Guid? layoutId) => new
    {
        Id = id,
        OwnerId = DemoData.Fleet.Owner,
        RegistrationNumber = plate,
        VehicleType = type,
        Make = make,
        Model = model,
        YearOfManufacture = year,
        SeatCount = seats,
        HasAirConditioning = true,
        Features = features,
        RoutePermitNumber = permit,
        DefaultSeatLayoutId = layoutId,
        Status = ReviewStatus.Approved,
        ReviewedBy = (Guid?)DemoData.Users.SuperAdmin,
        ReviewedAt = (DateTime?)SeededAt,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };
}
