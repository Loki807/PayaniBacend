using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Identity.Application.Auth;
using Payani.Identity.Application.Profile;

namespace Payani.Identity.IntegrationTests;

public sealed class AuthFlowTests(IdentityApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewPhone() => $"+9477{Random.Shared.Next(1000000, 9999999)}";

    [Fact]
    public async Task A_new_number_registers_as_a_customer_with_the_code_sent_by_SMS()
    {
        var phone = NewPhone();

        var auth = await api.SignInAsync(phone, fullName: "Kavitha Rajan");

        auth.IsNewUser.ShouldBeTrue();
        auth.User.PhoneNumber.ShouldBe(phone);
        auth.User.FullName.ShouldBe("Kavitha Rajan");
        auth.User.Roles.ShouldBe([PayaniRoles.Customer]);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(auth.AccessToken);
        jwt.Subject.ShouldBe(auth.User.Id.ToString());
        jwt.Claims.Where(claim => claim.Type == "role").Select(claim => claim.Value).ShouldBe([PayaniRoles.Customer]);
        jwt.Claims.Single(claim => claim.Type == "phone_number").Value.ShouldBe(phone);

        using var client = api.CreateClient(auth.AccessToken);
        var me = await client.GetFromJsonAsync<ProfileResponse>("/api/identity/me", Ct);
        me!.Id.ShouldBe(auth.User.Id);
    }

    [Fact]
    public async Task Local_numbers_are_normalised_to_E164()
    {
        using var client = api.CreateClient();
        var local = $"077{Random.Shared.Next(1000000, 9999999)}";

        var challenge = await IdentityApiFactory.RequestOtpAsync(client, local, "si");

        challenge.PhoneNumber.ShouldBe("+94" + local[1..]);
        api.Sms.LastLanguageFor(challenge.PhoneNumber).ShouldBe("si");
    }

    [Fact]
    public async Task Seeded_test_numbers_sign_in_with_the_test_code_and_get_their_roles()
    {
        var admin = await api.SignInAsync(DemoData.Phones.SuperAdmin, DemoData.TestOtpCode);
        var owner = await api.SignInAsync(DemoData.Phones.Owner, DemoData.TestOtpCode);

        admin.User.Roles.ShouldContain(PayaniRoles.SuperAdmin);
        owner.User.Roles.ShouldContain(PayaniRoles.Owner);
        owner.User.OwnerId.ShouldBe(DemoData.Fleet.Owner);
        api.Sms.WasSentTo(DemoData.Phones.SuperAdmin).ShouldBeFalse();
    }

    [Fact]
    public async Task A_wrong_code_is_refused_and_the_challenge_locks_after_five_tries()
    {
        using var client = api.CreateClient();
        var challenge = await IdentityApiFactory.RequestOtpAsync(client, NewPhone());
        var right = api.Sms.LastCodeFor(challenge.PhoneNumber);
        var wrong = right == "000000" ? "111111" : "000000";

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/identity/auth/otp/verify", new VerifyOtpRequest(challenge.ChallengeId, wrong, null, null, null), Ct);
            response.IsSuccessStatusCode.ShouldBeFalse($"attempt {attempt}");
        }

        var late = await client.PostAsJsonAsync("/api/identity/auth/otp/verify", new VerifyOtpRequest(challenge.ChallengeId, right, null, null, null), Ct);
        late.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Asking_for_a_second_code_at_once_is_throttled()
    {
        using var client = api.CreateClient();
        var phone = NewPhone();
        await IdentityApiFactory.RequestOtpAsync(client, phone);

        var second = await client.PostAsJsonAsync("/api/identity/auth/otp/request", new RequestOtpRequest(phone, null), Ct);

        second.IsSuccessStatusCode.ShouldBeFalse();
        (await second.Content.ReadAsStringAsync(Ct)).ShouldContain("otp.throttled");
    }

    [Fact]
    public async Task Refresh_rotates_and_reusing_an_old_token_ends_every_session_of_that_login()
    {
        using var client = api.CreateClient();
        var auth = await api.SignInAsync(NewPhone());

        var first = await client.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(auth.RefreshToken), Ct);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = (await first.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        rotated.RefreshToken.ShouldNotBe(auth.RefreshToken);

        var replay = await client.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(auth.RefreshToken), Ct);
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var afterReplay = await client.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(rotated.RefreshToken), Ct);
        afterReplay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ends_the_refresh_token()
    {
        using var client = api.CreateClient();
        var auth = await api.SignInAsync(NewPhone());

        var logout = await client.PostAsJsonAsync("/api/identity/auth/logout", new LogoutRequest(auth.RefreshToken), Ct);
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var refresh = await client.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(auth.RefreshToken), Ct);
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
