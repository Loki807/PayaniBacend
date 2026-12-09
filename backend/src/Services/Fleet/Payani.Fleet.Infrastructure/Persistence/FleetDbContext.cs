using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Infrastructure.Persistence;

/// <summary>FleetDb: owners, vehicles, drivers and their documents, with the admin approval status of each.</summary>
public sealed class FleetDbContext(DbContextOptions<FleetDbContext> options) : PayaniDbContext(options), IFleetDbContext
{
    public const string SchemaName = "fleet";

    public DbSet<Owner> Owners => Set<Owner>();

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    public DbSet<Driver> Drivers => Set<Driver>();

    public DbSet<FleetDocument> Documents => Set<FleetDocument>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Owner>(ConfigureOwner);
        modelBuilder.Entity<Vehicle>(ConfigureVehicle);
        modelBuilder.Entity<Driver>(ConfigureDriver);
        modelBuilder.Entity<FleetDocument>(ConfigureDocument);
        FleetSeed.Apply(modelBuilder);
    }

    private static void ConfigureReview<T>(EntityTypeBuilder<T> builder)
        where T : Reviewable
    {
        builder.Property(entity => entity.Status).HasConversion<byte>();
        builder.Property(entity => entity.ReviewNote).HasMaxLength(500);
        builder.HasIndex(entity => entity.Status);
        builder.Ignore(entity => entity.IsApproved);
    }

    private static void ConfigureOwner(EntityTypeBuilder<Owner> builder)
    {
        builder.ToTable("Owners");
        ConfigureReview(builder);
        builder.Property(owner => owner.OwnerType).HasConversion<byte>();
        builder.Property(owner => owner.BusinessName).HasMaxLength(150).IsRequired();
        builder.Property(owner => owner.ContactName).HasMaxLength(100).IsRequired();
        builder.Property(owner => owner.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(owner => owner.Email).HasMaxLength(200).IsUnicode(false);
        builder.Property(owner => owner.NicNumber).HasMaxLength(12).IsUnicode(false).IsRequired();
        builder.Property(owner => owner.BusinessRegistrationNumber).HasMaxLength(30).IsUnicode(false);
        builder.Property(owner => owner.Address).HasMaxLength(300).IsRequired();
        builder.Property(owner => owner.City).HasMaxLength(60).IsRequired();
        builder.HasIndex(owner => owner.UserId).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(owner => owner.NicNumber);
        builder.OwnsOne(owner => owner.BankAccount, bank =>
        {
            bank.Property(account => account.BankName).HasColumnName("BankName").HasMaxLength(100);
            bank.Property(account => account.BranchName).HasColumnName("BankBranch").HasMaxLength(100);
            bank.Property(account => account.AccountName).HasColumnName("BankAccountName").HasMaxLength(100);
            bank.Property(account => account.AccountNumber).HasColumnName("BankAccountNumber").HasMaxLength(30).IsUnicode(false);
        });
    }

    private static void ConfigureVehicle(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles", table => table.HasCheckConstraint("CK_Vehicles_SeatCount", "[SeatCount] BETWEEN 1 AND 80"));
        ConfigureReview(builder);
        builder.Property(vehicle => vehicle.RegistrationNumber).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(vehicle => vehicle.RegistrationNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.Property(vehicle => vehicle.VehicleType).HasConversion<byte>();
        builder.Property(vehicle => vehicle.Make).HasMaxLength(50).IsRequired();
        builder.Property(vehicle => vehicle.Model).HasMaxLength(50).IsRequired();
        builder.Property(vehicle => vehicle.Features).HasMaxLength(300);
        builder.Property(vehicle => vehicle.RoutePermitNumber).HasMaxLength(30).IsUnicode(false);
        builder.HasIndex(vehicle => vehicle.OwnerId);
        builder.HasOne<Owner>().WithMany().HasForeignKey(vehicle => vehicle.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureDriver(EntityTypeBuilder<Driver> builder)
    {
        builder.ToTable("Drivers");
        ConfigureReview(builder);
        builder.Property(driver => driver.FullName).HasMaxLength(100).IsRequired();
        builder.Property(driver => driver.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(driver => driver.NicNumber).HasMaxLength(12).IsUnicode(false).IsRequired();
        builder.Property(driver => driver.LicenceNumber).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(driver => driver.OwnerId);
        builder.HasIndex(driver => new { driver.OwnerId, driver.PhoneNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(driver => driver.UserId).HasFilter("[UserId] IS NOT NULL");
        builder.HasOne<Owner>().WithMany().HasForeignKey(driver => driver.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureDocument(EntityTypeBuilder<FleetDocument> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(document => document.Id);
        builder.Property(document => document.Subject).HasConversion<byte>();
        builder.Property(document => document.DocumentType).HasConversion<byte>();
        builder.Property(document => document.Status).HasConversion<byte>();
        builder.Property(document => document.StoragePath).HasMaxLength(400).IsRequired();
        builder.Property(document => document.FileName).HasMaxLength(200).IsRequired();
        builder.Property(document => document.ContentType).HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(document => document.DocumentNumber).HasMaxLength(40);
        builder.Property(document => document.RejectionReason).HasMaxLength(500);
        builder.HasIndex(document => new { document.Subject, document.SubjectId });
        builder.HasIndex(document => new { document.Status, document.CreatedAt });
        builder.HasIndex(document => document.ExpiresOn).HasFilter("[ExpiresOn] IS NOT NULL");
        builder.HasOne<Owner>().WithMany().HasForeignKey(document => document.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}
