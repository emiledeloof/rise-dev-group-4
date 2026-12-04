using System.Net;
using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

public class BookingService(HttpClient httpClient, Toolbelt.Blazor.I18nText.I18nText i18nText) : IBookingService
{
    public async Task<Result<BookingDto.GuestDetail>> GetGuestDetailAsync(
        BookingRequest.GuestDetail request,
        CancellationToken ctx = default)
    {
        // POST so the token and the email address stay out of the url and the server logs
        var response = await httpClient.PostAsJsonAsync("/api/bookings/guest-detail", request, ctx);

        return await ReadCommandResultAsync<BookingDto.GuestDetail>(response, ctx);
    }

    public async Task<Result<BookingDto.GuestDetail>> GuestCancelAsync(
        BookingRequest.GuestCancel request,
        CancellationToken ctx = default)
    {
        // POST like the detail, the token and the email address stay out of the url
        var response = await httpClient.PostAsJsonAsync("/api/bookings/guest-cancel", request, ctx);

        return await ReadCommandResultAsync<BookingDto.GuestDetail>(response, ctx);
    }

    public async Task<Result<BookingDto.Detail>> GetDetailByCheckoutSessionAsync(
        string checkoutSessionId,
        CancellationToken cancellationToken = default)
    {
        var encodedSessionId = Uri.EscapeDataString(checkoutSessionId);
        // ! GetAsync and not GetFromJsonAsync, that one throws on the 503 of OfflineHandler and the confirmation page polls
        var response = await httpClient.GetAsync($"/api/bookings/checkout-session/{encodedSessionId}", cancellationToken);

        return await ResultReader.ReadAsync<BookingDto.Detail>(response, cancellationToken);
    }

    // POST so the email stays in the body
    public async Task<Result<BookingDto.Detail>> GetConfirmationAsync(
        BookingRequest.GuestDetail request,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/bookings/confirmation", request, cancellationToken);
        return await ResultReader.ReadAsync<BookingDto.Detail>(response, cancellationToken);
    }

    public async Task<Result<BookingResponse.Create>> CreateAsync(
        BookingRequest.Create request,
        CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(request),
        };
        // the language picked on the site is saved on the booking, eg for the confirmation email
        // ! set here and not in a message handler, the handlers live in an other di scope with an other I18nText
        message.Headers.AcceptLanguage.ParseAdd(await i18nText.GetCurrentLanguageAsync());
        var response = await httpClient.SendAsync(message, cancellationToken);

        // the rate limiter answers without a Result body
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return Result.Unavailable("You made several bookings in a short time. Please try again in 30 minutes or contact us.");

        return (await response.Content
            .ReadFromJsonAsync<Result<BookingResponse.Create>>(
                cancellationToken: cancellationToken))!;
    }

    public async Task<Result<BookingResponse.CheckoutSession>> CreateCheckoutSessionAsync(
        BookingRequest.CreateCheckoutSession request,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/api/bookings/{request.BookingId}/checkout-session",
            request,
            cancellationToken);

        return (await response.Content
            .ReadFromJsonAsync<Result<BookingResponse.CheckoutSession>>(
                cancellationToken: cancellationToken))!;
    }

    /// <summary>
    /// reads the Result of a command that changes a booking, any answer without a Result becomes an error
    /// </summary>
    internal static async Task<Result<T>> ReadCommandResultAsync<T>(HttpResponseMessage response, CancellationToken ctx)
    {
        // only these codes hold a Result body, a 401 or a 503 has none
        var result = response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest
            or HttpStatusCode.NotFound or HttpStatusCode.Conflict
            ? await response.Content.ReadFromJsonAsync<Result<T>>(cancellationToken: ctx)
            : null;

        // a FastEndpoints validation error is a 400 without a Result, it would be read as a success
        if (result is null || result.IsSuccess != response.IsSuccessStatusCode)
            return Result.Error($"The server answered {(int)response.StatusCode}.");

        return result;
    }
}
