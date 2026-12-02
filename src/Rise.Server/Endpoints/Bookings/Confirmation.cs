using Rise.Shared.Bookings;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Confirmation of a booking without Stripe, eg pay on site, for the guest who has the link and knows its email address.
/// </summary>
public sealed class Confirmation(IBookingService bookingService)
    : Endpoint<BookingRequest.GuestDetail, Result<BookingDto.Detail>>
{
    public override void Configure()
    {
        Post("/api/bookings/confirmation");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<BookingDto.Detail>> ExecuteAsync(BookingRequest.GuestDetail req, CancellationToken ctx)
        => bookingService.GetConfirmationAsync(req, ctx);
}
