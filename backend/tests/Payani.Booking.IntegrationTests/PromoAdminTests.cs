using System.Net;
using System.Net.Http.Json;
using Payani.Booking.Application.Admin;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.IntegrationTests;

[Collection(BookingCollection.Name)]
public sealed class PromoAdminTests(BookingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Operations_create_change_and_switch_off_promo_codes()
    {
        using var operations = factory.Operations();
        var code = "JAFFNA" + Random.Shared.Next(1000, 9999);
        var create = await operations.PostAsJsonAsync("/api/booking/admin/promo-codes", Request(code.ToLowerInvariant()), Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.OK, await create.Content.ReadAsStringAsync(Ct));
        var promo = (await create.Content.ReadFromJsonAsync<PromoCodeResponse>(Ct))!;
        promo.Code.ShouldBe(code);
        promo.IsActive.ShouldBeTrue();

        var duplicate = await operations.PostAsJsonAsync("/api/booking/admin/promo-codes", Request(code), Ct);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var update = await operations.PutAsJsonAsync($"/api/booking/admin/promo-codes/{promo.Id}", new UpdatePromoCodeRequest("Weekend offer", DateTime.UtcNow.AddDays(60), 500m, 100, 2), Ct);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = (await update.Content.ReadFromJsonAsync<PromoCodeResponse>(Ct))!;
        updated.MaxDiscount.ShouldBe(500m);
        updated.PerUserLimit.ShouldBe(2);

        var endBeforeStart = await operations.PutAsJsonAsync($"/api/booking/admin/promo-codes/{promo.Id}", new UpdatePromoCodeRequest("Weekend offer", DateTime.UtcNow.AddDays(-30), null, null, 1), Ct);
        endBeforeStart.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var off = await operations.PostAsync($"/api/booking/admin/promo-codes/{promo.Id}/deactivate", null, Ct);
        (await off.Content.ReadFromJsonAsync<PromoCodeResponse>(Ct))!.IsActive.ShouldBeFalse();

        var list = await operations.GetFromJsonAsync<PagedResult<PromoCodeResponse>>($"/api/booking/admin/promo-codes?search={code}", Ct);
        list!.Items.ShouldHaveSingleItem().TotalDiscount.ShouldBe(0m);
        var redemptions = await operations.GetFromJsonAsync<List<PromoRedemptionResponse>>($"/api/booking/admin/promo-codes/{promo.Id}/redemptions", Ct);
        redemptions.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Promo_codes_are_checked_and_only_operations_may_change_them()
    {
        using var operations = factory.Operations();
        var tooMuch = await operations.PostAsJsonAsync("/api/booking/admin/promo-codes", Request("BIG" + Random.Shared.Next(1000, 9999)) with { Value = 150m }, Ct);
        tooMuch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var spaces = await operations.PostAsJsonAsync("/api/booking/admin/promo-codes", Request("TWO WORDS"), Ct);
        spaces.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var finance = factory.Finance();
        (await finance.GetAsync("/api/booking/admin/promo-codes", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await finance.PostAsJsonAsync("/api/booking/admin/promo-codes", Request("FIN" + Random.Shared.Next(1000, 9999)), Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var customer = factory.Customer();
        (await customer.GetAsync("/api/booking/admin/promo-codes", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static CreatePromoCodeRequest Request(string code) =>
        new(code, "10% off", DiscountType.Percent, 10m, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30), 1000m, null, null, 1, TripType.Bus, null);
}
