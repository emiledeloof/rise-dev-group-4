using Rise.Shared.Bookings;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Returns a booking to the guest who has the link and knows its email address, guests have no account.
/// </summary>
public sealed class GuestDetail(IBookingService bookingService)
    : Endpoint<BookingRequest.GuestDetail, Result<BookingDto.GuestDetail>>
{
    public override void Configure()
    {
        Post("/api/bookings/guest-detail");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<BookingDto.GuestDetail>> ExecuteAsync(
        BookingRequest.GuestDetail req,
        CancellationToken ctx)
    {
        return bookingService.GetGuestDetailAsync(req, ctx);
    }
}
