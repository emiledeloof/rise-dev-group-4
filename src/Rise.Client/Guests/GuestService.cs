using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Guests;

namespace Rise.Client.Guests;

/// <summary>
/// Client-side implementation of <see cref="IGuestService"/> for Blazor WebAssembly.
/// Communicates with the backend FastEndpoints API over HTTP.
/// </summary>
/// <param name="httpClient">The typed HttpClient configured with the backend API base address.</param>
public class GuestService(HttpClient httpClient) : IGuestService
{
    /// <summary>
    /// Sends a POST request containing the guest registration payload to "/api/guests"
    /// and deserializes the JSON response into an Ardalis <see cref="Result{T}"/>.
    /// </summary>
    /// <param name="request">The guest registration data entered into the Blazor form.</param>
    /// <param name="ctx">Cancellation token for aborting the HTTP request if needed.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> containing <see cref="GuestResponse.Create"/> with the new Guest ID,
    /// or validation/conflict errors returned by the server.
    /// </returns>
    public async Task<Result<GuestResponse.Create>> CreateAsync(GuestRequest.Create request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/guests", request, ctx);
        var result = await response.Content.ReadFromJsonAsync<Result<GuestResponse.Create>>(cancellationToken: ctx);
        return result!;
    }

    /// <summary>
    /// get on the guests url with the search and the page in the query string, admin only so the cookie is sent
    /// </summary>
    public async Task<Result<GuestResponse.Index>> GetIndexAsync(GuestRequest.Index request, CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync($"/api/guests{request}", ctx);
        return await ResultReader.ReadAsync<GuestResponse.Index>(response, ctx);
    }

    /// <summary>
    /// delete on the personal data of the guest, admin only so the cookie is sent
    /// </summary>
    public async Task<Result> DeletePersonalDataAsync(int guestId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"/api/guests/{guestId}/personal-data", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>
    /// put on the on-site payment of the guest, admin only so the cookie is sent
    /// </summary>
    public async Task<Result> SetOnSitePaymentAsync(GuestRequest.SetOnSitePayment request, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/api/guests/{request.GuestId}/on-site-payment", request, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>
    /// post with the email in the body, public
    /// </summary>
    public async Task<Result<GuestResponse.OnSitePaymentEligibility>> GetOnSitePaymentEligibilityAsync(
        GuestRequest.OnSitePaymentEligibility request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/guests/on-site-payment-eligibility", request, ctx);
        return await ResultReader.ReadAsync<GuestResponse.OnSitePaymentEligibility>(response, ctx);
    }
}
