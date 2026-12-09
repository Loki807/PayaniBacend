using System.Net;
using System.Net.Http.Json;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Trip.Application.Admin;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;
using T = Payani.BuildingBlocks.Contracts.Seed.DemoData.Trip;

namespace Payani.Trip.IntegrationTests;

/// <summary>Admin panel: stops, routes, pricing and who may change what.</summary>
public sealed class AdminTests(TripApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Operations_builds_a_new_route_and_customers_find_it_by_slug()
    {
        using var admin = factory.Operations();
        var mullaitivu = await CreateStopAsync(admin, "MUL", new NameRequest("Mullaitivu", "முல்லைத்தீவு", "මුලතිව්"), 9.2671m, 80.8142m);
        var mankulam = await CreateStopAsync(admin, "MAN", new NameRequest("Mankulam", "மாங்குளம்", "මාන්කුලම"), 9.1320m, 80.4430m);

        var withPickup = await admin.PostAsJsonAsync($"/api/trip/admin/stops/{mullaitivu.Id}/pickup-points",
            new PickupPointRequest(new NameRequest("Mullaitivu Bus Stand", "முல்லைத்தீவு பேருந்து நிலையம்", "මුලතිව් බස් නැවතුම්පොළ"), "Main Street", 9.2680m, 80.8130m), Ct);
        (await withPickup.Content.ReadFromJsonAsync<AdminStopResponse>(Ct))!.PickupPoints.ShouldHaveSingleItem().SortOrder.ShouldBe(1);

        var create = await admin.PostAsJsonAsync("/api/trip/admin/routes", new CreateRouteRequest(
            "MUL-VAV", null, "Mullaitivu to Vavuniya", mullaitivu.Id, T.StopVavuniya, 75m, 110,
            [
                new RouteStopRequest(mullaitivu.Id, 0, 0m),
                new RouteStopRequest(T.StopVavuniya, 110, 75m),
            ]), Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync(Ct));
        var route = (await create.Content.ReadFromJsonAsync<RouteDetail>(Ct))!;
        route.Route.Slug.ShouldBe("mullaitivu-to-vavuniya");

        // Add a stop in the middle: the old stop rows are replaced in one transaction.
        var replaced = await admin.PutAsJsonAsync($"/api/trip/admin/routes/{route.Route.Id}/stops", new ReplaceRouteStopsRequest(
            [
                new RouteStopRequest(mullaitivu.Id, 0, 0m),
                new RouteStopRequest(mankulam.Id, 55, 40m, AllowsPickup: true, AllowsDrop: true),
                new RouteStopRequest(T.StopVavuniya, 110, 75m),
            ]), Ct);
        replaced.StatusCode.ShouldBe(HttpStatusCode.OK, await replaced.Content.ReadAsStringAsync(Ct));

        using var anonymous = factory.CreateClient();
        var published = await anonymous.GetFromJsonAsync<RouteDetail>("/api/trip/routes/mullaitivu-to-vavuniya?lang=ta", Ct);
        published!.Stops.Select(stop => stop.Stop.Code).ShouldBe(["MUL", "MAN", "VAV"]);
        published.Stops[1].Stop.Name.ShouldBe("மாங்குளம்");

        var duplicate = await admin.PostAsJsonAsync("/api/trip/admin/routes", new CreateRouteRequest(
            "MUL-VAV", "mullaitivu-to-vavuniya", "Again", mullaitivu.Id, T.StopVavuniya, 75m, 110,
            [new RouteStopRequest(mullaitivu.Id, 0, 0m), new RouteStopRequest(T.StopVavuniya, 110, 75m)]), Ct);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await admin.PostAsync($"/api/trip/admin/routes/{route.Route.Id}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anonymous.GetAsync("/api/trip/routes/mullaitivu-to-vavuniya", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_route_must_start_at_its_origin_and_routes_with_schedules_stay_active()
    {
        using var admin = factory.Operations();

        var wrongStart = await admin.PostAsJsonAsync("/api/trip/admin/routes", new CreateRouteRequest(
            "KAN-CMB", null, "Kandy to Colombo", T.StopKandy, T.StopColombo, 115m, 180,
            [new RouteStopRequest(T.StopColombo, 0, 0m), new RouteStopRequest(T.StopKandy, 180, 115m)]), Ct);
        var inUse = await admin.PostAsync($"/api/trip/admin/routes/{T.RouteJaffnaColombo}/deactivate", null, Ct);
        var stopInUse = await admin.PostAsync($"/api/trip/admin/stops/{T.StopVavuniya}/deactivate", null, Ct);

        wrongStart.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        inUse.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        stopInUse.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Stops_outside_Sri_Lanka_are_refused()
    {
        using var admin = factory.Operations();

        var response = await admin.PostAsJsonAsync("/api/trip/admin/stops",
            new CreateStopRequest("CHN", new NameRequest("Chennai", "சென்னை", "චෙන්නායි"), "Chennai", StopType.City, 13.08m, 80.27m, null), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Finance_sets_prices_and_a_new_default_refund_policy_replaces_the_old_one()
    {
        using var finance = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Finance);
        using var operations = factory.Operations();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var rule = new CreatePricingRuleRequest("Thai Pongal", PriceAdjustmentType.Percent, 10m, today.AddDays(30), today.AddDays(33), 50, T.RouteJaffnaColombo, TripType.Bus);
        (await operations.PostAsJsonAsync("/api/trip/admin/pricing-rules", rule, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var created = await finance.PostAsJsonAsync("/api/trip/admin/pricing-rules", rule, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync(Ct));
        (await created.Content.ReadFromJsonAsync<PricingRuleResponse>(Ct))!.RouteName.ShouldNotBeNullOrEmpty();

        var policy = await finance.PostAsJsonAsync("/api/trip/admin/cancellation-policies", new CreateCancellationPolicyRequest(
            "Van policy", TripType.SharedVan, IsDefault: true, [new PolicyRuleRequest(24, 100m), new PolicyRuleRequest(6, 50m)]), Ct);
        policy.StatusCode.ShouldBe(HttpStatusCode.OK, await policy.Content.ReadAsStringAsync(Ct));

        var policies = (await finance.GetFromJsonAsync<List<CancellationPolicyResponse>>("/api/trip/admin/cancellation-policies", Ct))!;
        policies.Count(item => item.IsDefault && item.TripType == TripType.SharedVan).ShouldBe(1);
        policies.ShouldContain(item => item.IsDefault && item.Id == T.DefaultCancellationPolicy);
    }

    [Fact]
    public async Task Dashboard_summary_and_role_checks()
    {
        using var support = factory.Support();
        using var customer = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);

        var summary = await support.GetFromJsonAsync<TripAdminSummary>("/api/trip/admin/summary", Ct);
        summary!.ActiveOperators.ShouldBeGreaterThanOrEqualTo(1);
        summary.ActiveRoutes.ShouldBeGreaterThanOrEqualTo(2);
        (await support.PostAsJsonAsync("/api/trip/admin/stops", new CreateStopRequest("XXX", new NameRequest("X", "X", "X"), "X", StopType.City, 7m, 80m, null), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/trip/admin/summary", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<AdminStopResponse> CreateStopAsync(HttpClient admin, string code, NameRequest name, decimal latitude, decimal longitude)
    {
        var response = await admin.PostAsJsonAsync("/api/trip/admin/stops", new CreateStopRequest(code, name, name.En, StopType.City, latitude, longitude, null), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<AdminStopResponse>(Ct))!;
    }
}
