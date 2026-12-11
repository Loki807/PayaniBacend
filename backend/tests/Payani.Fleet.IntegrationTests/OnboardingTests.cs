using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Fleet.Application.Admin;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Application.Drivers;
using Payani.Fleet.Application.Owners;
using Payani.Fleet.Application.Vehicles;
using Payani.Fleet.Domain;
using Payani.ServiceDefaults.Security;

namespace Payani.Fleet.IntegrationTests;

/// <summary>The whole owner journey: apply, upload documents, admin review, approval and the events it sends.</summary>
public sealed class OnboardingTests(FleetApiFactory factory)
{
    // Smallest valid PNG: the upload checks the file's real type, not its name.
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Owner_vehicle_and_driver_are_approved_after_their_documents_are_accepted()
    {
        var userId = Guid.NewGuid();
        using var user = factory.ClientFor(userId, PayaniRoles.Customer);
        using var admin = factory.Operations();

        var owner = await RegisterOwnerAsync(user, "Vanni Travels");
        owner.Status.ShouldBe(ReviewStatus.PendingReview);
        owner.MissingDocuments.ShouldBe([DocumentType.NationalIdentityCard]);

        // Approving without the NIC is refused and says what is missing.
        var early = await admin.PostAsync($"/api/fleet/admin/owners/{owner.Id}/approve", null, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("NationalIdentityCard");

        await UploadAndAcceptAsync(user, admin, DocumentSubject.Owner, owner.Id, DocumentType.NationalIdentityCard);
        var approved = await admin.PostAsync($"/api/fleet/admin/owners/{owner.Id}/approve", null, Ct);
        approved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await approved.Content.ReadFromJsonAsync<AdminOwnerDetail>(Ct))!.Owner.Status.ShouldBe(ReviewStatus.Approved);
        var ownerEvent = await factory.Events.WaitForAsync<OwnerApproved>(e => e.OwnerId == owner.Id);
        ownerEvent.UserId.ShouldBe(userId);
        ownerEvent.BusinessName.ShouldBe("Vanni Travels");

        // Payment Service gets the payee; the bank account follows when the owner adds it.
        (await factory.Events.WaitForAsync<OwnerPayeeUpdated>(e => e.OwnerId == owner.Id)).AccountNumber.ShouldBeNull();
        using (var approvedOwner = factory.ClientFor(new TokenSubject(userId, FleetApiFactory.RandomPhone(), [PayaniRoles.Owner], OwnerId: owner.Id)))
        {
            var bank = await approvedOwner.PutAsJsonAsync("/api/fleet/owners/me/bank-account", new BankAccountRequest("Bank of Ceylon", "Vavuniya", "Vanni Travels", "7788990011"), Ct);
            bank.StatusCode.ShouldBe(HttpStatusCode.OK, await bank.Content.ReadAsStringAsync(Ct));
        }

        var payee = await factory.Events.WaitForAsync<OwnerPayeeUpdated>(e => e.OwnerId == owner.Id && e.AccountNumber != null);
        payee.AccountNumber.ShouldBe("7788990011");
        payee.BankName.ShouldBe("Bank of Ceylon");

        // A van needs registration, insurance and revenue licence (no route permit).
        var plate = $"NP {(char)('A' + Random.Shared.Next(26))}{(char)('A' + Random.Shared.Next(26))}-{Random.Shared.Next(1000, 9999)}";
        var vehicleResponse = await user.PostAsJsonAsync("/api/fleet/vehicles",
            new RegisterVehicleRequest(plate, VehicleType.Van, "Toyota", "KDH", 2019, 14, true, "usb-charging", null, null), Ct);
        vehicleResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var vehicle = (await vehicleResponse.Content.ReadFromJsonAsync<VehicleResponse>(Ct))!;
        vehicle.MissingDocuments.Count.ShouldBe(3);
        foreach (var type in vehicle.MissingDocuments)
        {
            await UploadAndAcceptAsync(user, admin, DocumentSubject.Vehicle, vehicle.Id, type);
        }

        (await admin.PostAsync($"/api/fleet/admin/vehicles/{vehicle.Id}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var vehicleEvent = await factory.Events.WaitForAsync<VehicleApproved>(e => e.VehicleId == vehicle.Id);
        vehicleEvent.SeatCount.ShouldBe(14);
        vehicleEvent.OwnerId.ShouldBe(owner.Id);

        var driverPhone = FleetApiFactory.RandomPhone();
        var driverResponse = await user.PostAsJsonAsync("/api/fleet/drivers",
            new RegisterDriverRequest("Kumar Selvam", driverPhone, "198512345678", "B1234567", DateOnly.FromDateTime(DateTime.UtcNow.AddYears(3))), Ct);
        driverResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var driver = (await driverResponse.Content.ReadFromJsonAsync<DriverResponse>(Ct))!;
        foreach (var type in driver.MissingDocuments)
        {
            await UploadAndAcceptAsync(user, admin, DocumentSubject.Driver, driver.Id, type);
        }

        (await admin.PostAsync($"/api/fleet/admin/drivers/{driver.Id}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var driverEvent = await factory.Events.WaitForAsync<DriverApproved>(e => e.DriverId == driver.Id);
        driverEvent.PhoneNumber.ShouldBe(driverPhone);
    }

    [Fact]
    public async Task Suspending_an_owner_publishes_OwnerSuspended()
    {
        using var user = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);
        using var admin = factory.Operations();
        var owner = await RegisterOwnerAsync(user, "Mannar Express");
        await UploadAndAcceptAsync(user, admin, DocumentSubject.Owner, owner.Id, DocumentType.NationalIdentityCard);
        (await admin.PostAsync($"/api/fleet/admin/owners/{owner.Id}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await admin.PostAsJsonAsync($"/api/fleet/admin/owners/{owner.Id}/suspend", new ReasonRequest("Permit expired and not renewed"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.Events.WaitForAsync<OwnerSuspended>(e => e.OwnerId == owner.Id)).Reason.ShouldBe("Permit expired and not renewed");
    }

    [Fact]
    public async Task Upload_refuses_a_file_that_is_not_a_document_or_photo()
    {
        using var user = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);
        var owner = await RegisterOwnerAsync(user, "Point Pedro Tours");

        using var form = Form(DocumentSubject.Owner, owner.Id, DocumentType.NationalIdentityCard, "nic.png", "MZ fake executable"u8.ToArray());
        var response = await user.PostAsync("/api/fleet/documents", form, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Owners_only_see_their_own_documents()
    {
        using var first = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);
        using var second = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);
        var owner = await RegisterOwnerAsync(first, "Kayts Ferry Vans");
        using var form = Form(DocumentSubject.Owner, owner.Id, DocumentType.NationalIdentityCard, "nic.png", Png);
        var upload = await first.PostAsync("/api/fleet/documents", form, Ct);
        var document = (await upload.Content.ReadFromJsonAsync<DocumentResponse>(Ct))!;

        (await first.GetAsync($"/api/fleet/documents/{document.Id}/file", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.GetAsync($"/api/fleet/documents/{document.Id}/file", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Support_can_review_but_not_approve_and_customers_cannot_open_the_admin_api()
    {
        using var support = factory.Support();
        using var customer = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);
        using var anonymous = factory.CreateClient();

        var list = await support.GetFromJsonAsync<PagedResult<AdminOwnerListItem>>("/api/fleet/admin/owners?status=2", Ct);
        list!.Items.ShouldContain(item => item.Id == DemoData.Fleet.Owner);
        (await support.PostAsync($"/api/fleet/admin/owners/{DemoData.Fleet.Owner}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/fleet/admin/summary", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.GetAsync("/api/fleet/owners/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<OwnerResponse> RegisterOwnerAsync(HttpClient user, string businessName)
    {
        var response = await user.PostAsJsonAsync("/api/fleet/owners",
            new RegisterOwnerRequest(OwnerType.Individual, businessName, "S. Tharshan", FleetApiFactory.RandomPhone(), "199012345678", null, null, "12 Hospital Road", "Jaffna"), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<OwnerResponse>(Ct))!;
    }

    private static async Task UploadAndAcceptAsync(HttpClient owner, HttpClient admin, DocumentSubject subject, Guid subjectId, DocumentType type)
    {
        using var form = Form(subject, subjectId, type, $"{type}.png", Png);
        var upload = await owner.PostAsync("/api/fleet/documents", form, Ct);
        upload.StatusCode.ShouldBe(HttpStatusCode.Created, await upload.Content.ReadAsStringAsync(Ct));
        var document = (await upload.Content.ReadFromJsonAsync<DocumentResponse>(Ct))!;

        var accept = await admin.PostAsync($"/api/fleet/admin/documents/{document.Id}/accept", null, Ct);
        accept.StatusCode.ShouldBe(HttpStatusCode.OK, await accept.Content.ReadAsStringAsync(Ct));
    }

    private static MultipartFormDataContent Form(DocumentSubject subject, Guid subjectId, DocumentType type, string fileName, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent
        {
            { new StringContent(subject.ToString()), "subject" },
            { new StringContent(subjectId.ToString()), "subjectId" },
            { new StringContent(type.ToString()), "documentType" },
            { new StringContent("DOC-" + Random.Shared.Next(10000, 99999)), "documentNumber" },
            { new StringContent(DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)).ToString("yyyy-MM-dd")), "expiresOn" },
            { file, "file", fileName },
        };
    }
}
