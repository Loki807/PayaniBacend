using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.HasIndex(user => user.PhoneNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.Property(user => user.FullName).HasMaxLength(100);
        builder.Property(user => user.Email).HasMaxLength(200).IsUnicode(false);
        builder.Property(user => user.LanguageCode).HasMaxLength(2).IsUnicode(false).IsRequired();
        builder.Property(user => user.Status).HasConversion<byte>();
        builder.Property(user => user.BlockedReason).HasMaxLength(300);
        builder.HasIndex(user => user.OwnerId).HasFilter("[OwnerId] IS NOT NULL");
        builder.HasIndex(user => user.DriverId).HasFilter("[DriverId] IS NOT NULL");
        builder.Ignore(user => user.RoleNames);
        builder.Ignore(user => user.IsBlocked);

        builder.HasMany(user => user.Roles).WithOne().HasForeignKey(role => role.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(user => user.Roles).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(user => user.SavedPassengers).WithOne().HasForeignKey(passenger => passenger.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(user => user.SavedPassengers).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRoles");
        builder.HasKey(role => new { role.UserId, role.Role });
        builder.Property(role => role.Role).HasMaxLength(20).IsUnicode(false);
        builder.Property(role => role.AssignedBy).HasMaxLength(64);
        builder.HasIndex(role => role.Role);
    }
}

internal sealed class SavedPassengerConfiguration : IEntityTypeConfiguration<SavedPassenger>
{
    public void Configure(EntityTypeBuilder<SavedPassenger> builder)
    {
        builder.ToTable("SavedPassengers");
        builder.HasKey(passenger => passenger.Id);
        builder.Property(passenger => passenger.FullName).HasMaxLength(100).IsRequired();
        builder.Property(passenger => passenger.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(passenger => passenger.Gender).HasConversion<byte>();
        builder.Property(passenger => passenger.IdentityNumber).HasMaxLength(20).IsUnicode(false);
        builder.HasIndex(passenger => passenger.UserId);
    }
}
