using System.Net;
using System.Net.Http.Json;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Identity.Application.Admin;
using Payani.Identity.Application.Auth;
using Payani.Identity.Application.Profile;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.IntegrationTests;

public sealed class ProfileAndAdminTests(IdentityApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewPhone() => $"+9476{Random.Shared.Next(1000000, 9999999)}";

    [Fact]
    public async Task A_customer_updates_their_profile_and_saved_passengers()
    {
        var auth = await api.SignInAsync(NewPhone());
        using var client = api.CreateClient(auth.AccessToken);

        var update = await client.PutAsJsonAsync("/api/identity/me", new UpdateProfileRequest("Arun Kumar", "arun@example.com", "ta"), Ct);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var profile = (await client.GetFromJsonAsync<ProfileResponse>("/api/identity/me", Ct))!;
        profile.FullName.ShouldBe("Arun Kumar");
        profile.LanguageCode.ShouldBe("ta");

        var add = await client.PostAsJsonAsync("/api/identity/me/passengers", new SavedPassengerRequest("Meena Kumar", "0771234567", Gender.Female, null, false), Ct);
        add.StatusCode.ShouldBe(HttpStatusCode.Created);
        var passenger = (await add.Content.ReadFromJsonAsync<SavedPassengerResponse>(Ct))!;
        passenger.IsDefault.ShouldBeTrue();
        passenger.PhoneNumber.ShouldBe("+94771234567");

        var delete = await client.DeleteAsync($"/api/identity/me/passengers/{passenger.Id}", Ct);
        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var list = (await client.GetFromJsonAsync<List<SavedPassengerResponse>>("/api/identity/me/passengers", Ct))!;
        list.ShouldBeEmpty();
    }

    [Fact]
    public async Task Profile_needs_a_token()
    {
        using var client = api.CreateClient();

        (await client.GetAsync("/api/identity/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Customers_cannot_use_admin_endpoints()
    {
        var auth = await api.SignInAsync(NewPhone());
        using var client = api.CreateClient(auth.AccessToken);

        (await client.GetAsync("/api/identity/admin/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_super_admin_grants_admin_roles_and_blocks_users_and_both_are_audited()
    {
        var target = await api.SignInAsync(NewPhone());
        var admin = await api.SignInAsync(DemoData.Phones.SuperAdmin, DemoData.TestOtpCode);
        using var client = api.CreateClient(admin.AccessToken);

        var grant = await client.PutAsJsonAsync($"/api/identity/admin/users/{target.User.Id}/admin-roles", new SetAdminRolesRequest([PayaniRoles.Support]), Ct);
        grant.IsSuccessStatusCode.ShouldBeTrue();
        var block = await client.PostAsJsonAsync($"/api/identity/admin/users/{target.User.Id}/block", new BlockUserRequest("Fake bookings"), Ct);
        block.IsSuccessStatusCode.ShouldBeTrue();

        var found = (await client.GetFromJsonAsync<PagedResult<UserSummary>>($"/api/identity/admin/users?search={Uri.EscapeDataString(target.User.PhoneNumber)}", Ct))!;
        found.Items.Single().Roles.ShouldContain(PayaniRoles.Support);
        found.Items.Single().Status.ShouldBe(UserStatus.Blocked);

        using var anonymous = api.CreateClient();
        var challenge = await anonymous.PostAsJsonAsync("/api/identity/auth/otp/request", new RequestOtpRequest(target.User.PhoneNumber, null), Ct);
        challenge.IsSuccessStatusCode.ShouldBeFalse();
        var refresh = await anonymous.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(target.RefreshToken), Ct);
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var audit = (await client.GetFromJsonAsync<PagedResult<AuditLogItem>>($"/api/identity/admin/audit-log?entityId={target.User.Id}", Ct))!;
        audit.Items.Select(item => item.Action).ShouldContain(action => action.Contains("block", StringComparison.OrdinalIgnoreCase));
        audit.Items.Count.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Operations_staff_cannot_change_admin_roles()
    {
        var operations = await api.SignInAsync(DemoData.Phones.Operations, DemoData.TestOtpCode);
        using var client = api.CreateClient(operations.AccessToken);

        var grant = await client.PutAsJsonAsync($"/api/identity/admin/users/{operations.User.Id}/admin-roles", new SetAdminRolesRequest([PayaniRoles.SuperAdmin]), Ct);

        grant.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_approved_owner_gets_the_owner_role_on_next_sign_in()
    {
        var phone = NewPhone();
        var user = await api.SignInAsync(phone);
        var ownerId = Guid.NewGuid();

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var bus = scope.ServiceProvider.GetRequiredService<IBus>();
            await bus.Publish(new OwnerApproved(ownerId, user.User.Id, "Nallur Travels", phone, DemoData.Users.SuperAdmin), Ct);
        }

        AuthResponse? again = null;
        for (var attempt = 0; attempt < 50 && again?.User.OwnerId != ownerId; attempt++)
        {
            await Task.Delay(200, Ct);
            using var client = api.CreateClient();
            var refreshed = await client.PostAsJsonAsync("/api/identity/auth/refresh", new RefreshRequest(again?.RefreshToken ?? user.RefreshToken), Ct);
            again = await refreshed.Content.ReadFromJsonAsync<AuthResponse>(Ct);
        }

        again!.User.OwnerId.ShouldBe(ownerId);
        again.User.Roles.ShouldContain(PayaniRoles.Owner);
    }
}
