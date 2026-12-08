using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Infrastructure.Persistence;

/// <summary>
/// Test users, one per role. They sign in with the fixed test code (123456) when Otp:EnableTestNumbers is true.
/// In production, change the SuperAdmin's phone number to a real one and turn test numbers off.
/// </summary>
internal static class IdentitySeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Apply(ModelBuilder modelBuilder)
    {
        var users = new[]
        {
            Seed(DemoData.Users.SuperAdmin, DemoData.Phones.SuperAdmin, "Payani Super Admin", "en", [PayaniRoles.SuperAdmin]),
            Seed(DemoData.Users.Operations, DemoData.Phones.Operations, "Operations Team", "en", [PayaniRoles.Operations]),
            Seed(DemoData.Users.Finance, DemoData.Phones.Finance, "Finance Team", "en", [PayaniRoles.Finance]),
            Seed(DemoData.Users.Support, DemoData.Phones.Support, "Support Team", "ta", [PayaniRoles.Support]),
            Seed(DemoData.Users.Customer, DemoData.Phones.Customer, "Demo Customer", "ta", []),
            Seed(DemoData.Users.DiasporaCustomer, DemoData.Phones.DiasporaCustomer, "Demo Diaspora Customer", "en", []),
            Seed(DemoData.Users.Owner, DemoData.Phones.Owner, "Demo Owner (Yarl Express)", "ta", [PayaniRoles.Owner], ownerId: DemoData.Fleet.Owner),
            Seed(DemoData.Users.Driver, DemoData.Phones.Driver, "Demo Driver", "ta", [PayaniRoles.Driver], ownerId: DemoData.Fleet.Owner, driverId: DemoData.Fleet.Driver),
        };

        modelBuilder.Entity<User>().HasData(users.Select(seed => seed.User));
        modelBuilder.Entity<UserRole>().HasData(users.SelectMany(seed => seed.Roles));
    }

    private static (object User, IEnumerable<object> Roles) Seed(Guid id, string phone, string name, string language, string[] extraRoles, Guid? ownerId = null, Guid? driverId = null)
    {
        var user = new
        {
            Id = id,
            PhoneNumber = phone,
            FullName = name,
            LanguageCode = language,
            Status = UserStatus.Active,
            OwnerId = ownerId,
            DriverId = driverId,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        };

        var roles = extraRoles.Prepend(PayaniRoles.Customer).Select(role => (object)new
        {
            UserId = id,
            Role = role,
            AssignedAt = SeededAt,
            AssignedBy = "seed",
        });

        return (user, roles.ToArray());
    }
}
