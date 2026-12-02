using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

/// <summary>
/// Client-side implementation of <see cref="IBookingAdminService"/> calling admin booking endpoints over HTTP.
/// </summary>
public class BookingAdminService(HttpClient httpClient) : IBookingAdminService
{
    public async Task<Result<BookingDto.AdminDetail>> GetDetailAsync(
        int bookingId,
        CancellationToken cancellationToken = default)
    {
        // GetAsync and not GetFromJsonAsync, an unknown booking comes back as a 404 that still holds the NotFound Result
        var response = await httpClient.GetAsync($"/api/bookings/{bookingId}", cancellationToken);

        // any other error, eg a 401 or a 503, has no Result body, so the page shows its error msg instead of crashing
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
            return Result.Error($"The server answered {(int)response.StatusCode}.");

        return (await response.Content.ReadFromJsonAsync<Result<BookingDto.AdminDetail>>(
            cancellationToken: cancellationToken))!;
    }

    public async Task<Result<BookingDto.Summary>> GetSummaryAsync(
        int bookingId,
        CancellationToken cancellationToken = default)
    {
        // same error handling as GetDetailAsync, a 404 still holds the NotFound Result
        var response = await httpClient.GetAsync($"/api/bookings/{bookingId}/summary", cancellationToken);

        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
            return Result.Error($"The server answered {(int)response.StatusCode}.");

        return (await response.Content.ReadFromJsonAsync<Result<BookingDto.Summary>>(
            cancellationToken: cancellationToken))!;
    }

    public async Task<Result<BookingResponse.Index>> GetIndexAsync(
        BookingRequest.Index request,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/api/bookings{request}", cancellationToken);

        return await ResultReader.ReadAsync<BookingResponse.Index>(response, cancellationToken);
    }

    public async Task<Result<BookingResponse.Matrix>> GetMatrixAsync(
        BookingRequest.Matrix request,
        CancellationToken cancellationToken = default)
    {
        var qs = $"?windowStart={request.WindowStart:yyyy-MM-dd}&windowDays={request.WindowDays}";
        var response = await httpClient.GetAsync($"/api/bookings/matrix{qs}", cancellationToken);

        return await ResultReader.ReadAsync<BookingResponse.Matrix>(response, cancellationToken);
    }

    public async Task<Result<BookingResponse.Cancel>> CancelAsync(
        BookingRequest.Cancel request,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/api/bookings/{request.BookingId}/cancel", request, cancellationToken);

        return await BookingService.ReadCommandResultAsync<BookingResponse.Cancel>(response, cancellationToken);
    }

    public async Task<Result<BookingResponse.Refund>> DecideRefundAsync(
        BookingRequest.DecideRefund request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync(
            $"/api/bookings/{request.BookingId}/rooms/{request.BookingRoomId}/refund-decision", request, ctx);

        return await BookingService.ReadCommandResultAsync<BookingResponse.Refund>(response, ctx);
    }

    public async Task<Result<BookingResponse.Refund>> RecordRefundAsync(
        BookingRequest.RecordRefund request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/api/bookings/{request.BookingId}/rooms/{request.BookingRoomId}/refund", request, ctx);

        return await BookingService.ReadCommandResultAsync<BookingResponse.Refund>(response, ctx);
    }

    public async Task<Result<BookingResponse.Refund>> UndoRefundAsync(
        BookingRequest.UndoRefund request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync(
            $"/api/bookings/{request.BookingId}/rooms/{request.BookingRoomId}/refund", ctx);

        return await BookingService.ReadCommandResultAsync<BookingResponse.Refund>(response, ctx);
    }
}
