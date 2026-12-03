using System.Net;
using Rise.Server.IntegrationTests.Infrastructure;

namespace Rise.Server.IntegrationTests.Security;

/// <summary>
/// the admin pages over the real cookie login, AllEndpointsShould only checks what the endpoints declare
/// </summary>
[Collection(ApiCollection.Name)]
public class AdminAccessShould(RiseApiFactory factory)
{
    /// <summary>
    /// one list of every admin feature, the ones the admin opens first
    /// </summary>
    public static TheoryData<string> AdminRoutes =>
    [
        "/api/bookings?Skip=0&Take=20",
        "/api/bookings/matrix",
        "/api/guests?Skip=0&Take=20",
        "/api/admin/rooms",
        "/api/room-types",
        "/api/room-closures",
        "/api/rates?Skip=0&Take=20",
        "/api/rate-pricing/settings",
    ];

    [Theory]
    [MemberData(nameof(AdminRoutes))]
    public async Task KeepAVisitorOut(string route)
    {
        var visitor = factory.CreateApiClient(allowAutoRedirect: false);

        var response = await visitor.GetAsync(route);

        ShouldBeRefused(response);
    }

    [Theory]
    [MemberData(nameof(AdminRoutes))]
    public async Task LetTheAdminIn(string route)
    {
        var admin = await factory.GetAdminClientAsync();

        var response = await admin.GetAsync(route);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task KeepTheAdminOutAfterTheLogout()
    {
        // ! its own login, a logout of the shared admin client would break the other tests
        var admin = await factory.LoginAsAdminAsync();
        (await admin.GetAsync("/api/admin/rooms")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await admin.PostAsync("/api/identity/accounts/logout", null)).EnsureSuccessStatusCode();

        ShouldBeRefused(await admin.GetAsync("/api/admin/rooms"));
    }

    // ? identity answers an api call without cookie with a redirect to its login page, not with a 401
    private static void ShouldBeRefused(HttpResponseMessage response)
        => response.StatusCode.ShouldBeOneOf(HttpStatusCode.Redirect, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
}
