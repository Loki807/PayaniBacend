using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Domain;
using Payani.Identity.Domain.Otp;
using Payani.Identity.Domain.Tokens;
using Payani.Identity.Domain.Users;

namespace Payani.Services.Domain.Tests;

public sealed class OtpChallengeTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private static OtpChallenge Create(string code = "482913") =>
        OtpChallenge.Create("+94771234567", code, Now, TimeSpan.FromMinutes(5), maxAttempts: 3, requestIp: "203.0.113.7");

    [Fact]
    public void Correct_code_succeeds_once()
    {
        var challenge = Create();

        challenge.Verify("482913", Now.AddMinutes(1)).ShouldBe(OtpVerificationResult.Success);
        challenge.Verify("482913", Now.AddMinutes(1)).ShouldBe(OtpVerificationResult.AlreadyUsed);
    }

    [Fact]
    public void Code_is_stored_only_as_a_salted_hash()
    {
        var first = Create();
        var second = Create();

        first.CodeHash.ShouldNotContain("482913");
        first.CodeHash.ShouldNotBe(second.CodeHash);
    }

    [Fact]
    public void Wrong_code_counts_an_attempt_and_locks_after_the_limit()
    {
        var challenge = Create();

        challenge.Verify("000000", Now).ShouldBe(OtpVerificationResult.Invalid);
        challenge.Verify("111111", Now).ShouldBe(OtpVerificationResult.Invalid);
        challenge.Verify("222222", Now).ShouldBe(OtpVerificationResult.TooManyAttempts);
        challenge.Verify("482913", Now).ShouldBe(OtpVerificationResult.TooManyAttempts);
        challenge.RemainingAttempts.ShouldBe(0);
    }

    [Fact]
    public void Expired_code_is_refused()
    {
        Create().Verify("482913", Now.AddMinutes(5)).ShouldBe(OtpVerificationResult.Expired);
    }

    [Fact]
    public void Generated_codes_are_digits_of_the_requested_length()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => OtpChallenge.GenerateCode(6)).ToList();

        codes.ShouldAllBe(code => code.Length == 6 && code.All(char.IsAsciiDigit));
        codes.Distinct().Count().ShouldBeGreaterThan(150);
    }
}

public sealed class RefreshTokenTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Rotation_revokes_the_old_token_and_keeps_the_family()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), "raw-1", Now, TimeSpan.FromDays(30), "203.0.113.7", "Pixel 8");

        var next = token.Rotate("raw-2", Now.AddHours(1), TimeSpan.FromDays(30), "203.0.113.7");

        token.IsActive(Now.AddHours(1)).ShouldBeFalse();
        token.ReplacedByTokenId.ShouldBe(next.Id);
        next.FamilyId.ShouldBe(token.FamilyId);
        next.IsActive(Now.AddHours(1)).ShouldBeTrue();
        next.TokenHash.ShouldBe(RefreshToken.HashToken("raw-2"));
    }

    [Fact]
    public void A_rotated_token_cannot_be_rotated_again()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), "raw-1", Now, TimeSpan.FromDays(30), null, null);
        token.Rotate("raw-2", Now, TimeSpan.FromDays(30), null);

        Should.Throw<DomainException>(() => token.Rotate("raw-3", Now, TimeSpan.FromDays(30), null));
    }

    [Fact]
    public void Expired_token_is_not_active()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), "raw-1", Now, TimeSpan.FromDays(30), null, null);

        token.IsActive(Now.AddDays(30)).ShouldBeFalse();
    }
}

public sealed class UserTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_new_user_is_an_active_customer()
    {
        var user = User.Register("+94771234567", "ta", Now);

        user.RoleNames.ShouldBe([PayaniRoles.Customer]);
        user.Status.ShouldBe(UserStatus.Active);
        user.LanguageCode.ShouldBe("ta");
    }

    [Fact]
    public void Setting_admin_roles_replaces_only_admin_roles()
    {
        var user = User.Register("+94771234567", "en", Now);
        user.LinkOwner(Guid.NewGuid(), Now);
        user.SetAdminRoles([PayaniRoles.Operations, PayaniRoles.Support], Now, "admin");

        user.SetAdminRoles([PayaniRoles.Finance], Now, "admin");

        user.RoleNames.ShouldBe([PayaniRoles.Customer, PayaniRoles.Finance, PayaniRoles.Owner], ignoreOrder: true);
    }

    [Fact]
    public void Non_admin_roles_cannot_be_set_as_admin_roles()
    {
        var user = User.Register("+94771234567", "en", Now);

        Should.Throw<DomainException>(() => user.SetAdminRoles([PayaniRoles.Owner], Now, "admin"));
    }

    [Fact]
    public void The_customer_role_cannot_be_removed()
    {
        var user = User.Register("+94771234567", "en", Now);

        Should.Throw<DomainException>(() => user.RemoveRole(PayaniRoles.Customer));
    }

    [Fact]
    public void Linking_a_driver_adds_the_role_and_owner()
    {
        var user = User.Register("+94771234567", "si", Now);
        var ownerId = Guid.NewGuid();
        var driverId = Guid.NewGuid();

        user.LinkDriver(driverId, ownerId, Now);

        user.HasRole(PayaniRoles.Driver).ShouldBeTrue();
        user.DriverId.ShouldBe(driverId);
        user.OwnerId.ShouldBe(ownerId);
    }

    [Fact]
    public void Blocking_needs_a_reason()
    {
        var user = User.Register("+94771234567", "en", Now);

        Should.Throw<DomainException>(() => user.Block(" "));
        user.Block("Fake bookings");
        user.Status.ShouldBe(UserStatus.Blocked);
        user.Unblock();
        user.Status.ShouldBe(UserStatus.Active);
    }

    [Fact]
    public void The_first_saved_passenger_becomes_the_default_and_the_limit_is_enforced()
    {
        var user = User.Register("+94771234567", "en", Now);

        var first = user.AddPassenger(new PassengerDetails("Kavitha Rajan", "+94771111111", Gender.Female), makeDefault: false);
        first.IsDefault.ShouldBeTrue();

        for (var i = 2; i <= User.MaxSavedPassengers; i++)
        {
            user.AddPassenger(new PassengerDetails($"Passenger {i}", "+94772222222"), makeDefault: false);
        }

        Should.Throw<DomainException>(() => user.AddPassenger(new PassengerDetails("One too many", "+94773333333"), makeDefault: false));
    }
}
