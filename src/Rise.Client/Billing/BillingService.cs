using System.Net;
using System.Net.Http.Json;
using Rise.Shared.Billing;

namespace Rise.Client.Billing;

public class BillingService(HttpClient httpClient) : IBillingService
{
    public async Task<Result<BillingDto.Bill>> GetBillAsync(int bookingId, CancellationToken ctx = default)
    {
        // GetAsync and not GetFromJsonAsync, an unknown booking comes back as a 404 that still holds the NotFound Result
        var response = await httpClient.GetAsync($"/api/bookings/{bookingId}/bill", ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> AddLineAsync(BillingRequest.AddLine request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/lines", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> EditLineAsync(BillingRequest.EditLine request, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/api/bookings/{request.BookingId}/bill/lines/{request.LineId}", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> AddExtraServiceAsync(BillingRequest.AddExtraService request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/extra-services", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> DeleteLineAsync(BillingRequest.DeleteLine request, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"/api/bookings/{request.BookingId}/bill/lines/{request.LineId}", ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> RecordPaymentAsync(BillingRequest.RecordPayment request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/payments", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> DeletePaymentAsync(BillingRequest.DeletePayment request, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"/api/bookings/{request.BookingId}/bill/payments/{request.PaymentId}", ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> SettleAsync(BillingRequest.Settle request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/settle", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.Bill>> UndoSettlementAsync(BillingRequest.UndoSettlement request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/settle/undo", request, ctx);
        return await ReadAsync(response, ctx);
    }

    public async Task<Result<BillingDto.PaymentLinkResult>> CreatePaymentLinkAsync(BillingRequest.CreatePaymentLink request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/api/bookings/{request.BookingId}/bill/payment-link", request, ctx);
        var result = response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest
            or HttpStatusCode.NotFound or HttpStatusCode.Conflict
            ? await response.Content.ReadFromJsonAsync<Result<BillingDto.PaymentLinkResult>>(cancellationToken: ctx)
            : null;

        if (result is null || result.IsSuccess != response.IsSuccessStatusCode)
            return Result.Error($"The server answered {(int)response.StatusCode}.");

        return result;
    }

    public async Task<Result<BillingDto.Bill>> SendPaymentLinkAsync(BillingRequest.SendPaymentLink request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/api/bookings/{request.BookingId}/bill/payments/{request.PaymentId}/send-link", request, ctx);
        return await ReadAsync(response, ctx);
    }

    /// <summary>
    /// same rules as BookingService.CancelAsync, only these codes hold a Result body, a 401 or a 503 has none
    /// </summary>
    private static async Task<Result<BillingDto.Bill>> ReadAsync(HttpResponseMessage response, CancellationToken ctx)
    {
        // 422 is a Result.Error of the service, eg the payment link e-mail that could not be sent
        var result = response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest
            or HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity
            ? await response.Content.ReadFromJsonAsync<Result<BillingDto.Bill>>(cancellationToken: ctx)
            : null;

        // a FastEndpoints validation error is a 400 without a Result, it would be read as a success
        if (result is null || result.IsSuccess != response.IsSuccessStatusCode)
            return Result.Error($"The server answered {(int)response.StatusCode}.");

        return result;
    }
}
