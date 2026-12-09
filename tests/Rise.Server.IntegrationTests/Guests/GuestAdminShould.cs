using System.Net;
using System.Net.Http.Json;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.Guests;

namespace Rise.Server.IntegrationTests.Guests;

/// <summary>The guest list of the admin and the right to be forgotten (GDPR art. 17).</summary>
[Collection(ApiCollection.Name)]
public class GuestAdminShould(RiseApiFactory factory)
{
    [Fact]
    public async Task FindANewGuestByEmailInAnyCase()
    {
        var admin = await factory.GetAdminClientAsync();
        var email = AdminApi.UniqueEmail();
        var created = await CreateGuestAsync(admin, email);

        // ? postgres compares with case, the service must still find the guest
        var guests = await SearchAsync(admin, email.ToUpperInvariant());

        var guest = guests.ShouldHaveSingleItem();
        guest.Id.ShouldBe(created);
        guest.Email.ShouldBe(email);
    }

    [Fact]
    public async Task RefuseASecondGuestWithTheSameEmail()
    {
        var admin = await factory.GetAdminClientAsync();
        var email = AdminApi.UniqueEmail();
        await CreateGuestAsync(admin, email);

        var response = await admin.PostAsJsonAsync("/api/guests", AdminApi.GuestFor(email, lastName: "Byron"));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task EraseAGuestWithoutAStayToCome()
    {
        var admin = await factory.GetAdminClientAsync();
        var email = AdminApi.UniqueEmail();
        var guestId = await CreateGuestAsync(admin, email);

        (await admin.DeleteAsync($"/api/guests/{guestId}/personal-data")).EnsureSuccessStatusCode();

        (await SearchAsync(admin, email)).ShouldBeEmpty();
        // an erased guest is gone, a second erase finds nobody
        (await admin.DeleteAsync($"/api/guests/{guestId}/personal-data")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// ! erasing a guest who still comes would leave a booking nobody can contact
    /// </summary>
    [Fact]
    public async Task RefuseToEraseAGuestWithAStayToCome()
    {
        var admin = await factory.GetAdminClientAsync();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var room = await admin.CreateRoomWithRateAsync();
        var email = AdminApi.UniqueEmail();
        await factory.CreateApiClient().BookAsync(checkIn, checkOut, email, room);
        var guestId = (await SearchAsync(admin, email)).Single().Id;

        var response = await admin.DeleteAsync($"/api/guests/{guestId}/personal-data");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await SearchAsync(admin, email)).ShouldHaveSingleItem().Id.ShouldBe(guestId);
    }

    [Fact]
    public async Task ExportTheGuestListAsExcelAndPdf()
    {
        var admin = await factory.GetAdminClientAsync();
        var email = AdminApi.UniqueEmail();
        await CreateGuestAsync(admin, email);

        var excel = await admin.GetAsync($"/api/guests/excel?SearchTerm={email}");
        var pdf = await admin.GetAsync($"/api/guests/pdf?SearchTerm={email}");

        excel.StatusCode.ShouldBe(HttpStatusCode.OK);
        excel.Content.Headers.ContentType!.MediaType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        // an xlsx is a zip file
        StartOf(await excel.Content.ReadAsByteArrayAsync()).ShouldBe("PK");
        pdf.StatusCode.ShouldBe(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        StartOf(await pdf.Content.ReadAsByteArrayAsync(), 4).ShouldBe("%PDF");
    }

    private static async Task<int> CreateGuestAsync(HttpClient admin, string email)
        => (await (await admin.PostAsJsonAsync("/api/guests", AdminApi.GuestFor(email)))
            .ReadValueAsync<GuestResponse.Create>()).GuestId;

    private static async Task<IReadOnlyList<GuestDto.Index>> SearchAsync(HttpClient admin, string searchTerm)
        => (await (await admin.GetAsync($"/api/guests?SearchTerm={Uri.EscapeDataString(searchTerm)}&Skip=0&Take=20"))
            .ReadValueAsync<GuestResponse.Index>()).Guests;

    private static string StartOf(byte[] file, int length = 2) => System.Text.Encoding.ASCII.GetString(file, 0, length);
}
