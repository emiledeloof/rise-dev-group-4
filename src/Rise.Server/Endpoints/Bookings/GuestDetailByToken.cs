using Rise.Shared.Bookings;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Returns a booking to the guest who opened the link from the confirmation, guests have no account.
/// </summary>
public sealed class GuestDetailByToken(IBookingService bookingService)
    : Endpoint<BookingRequest.GuestDetailByToken, Result<BookingDto.GuestDetail>>
{
    public override void Configure()
    {
        Post("/api/bookings/guest-detail/by-token");
        AllowAnonymous();
        Throttle(hitLimit: 5, durationSeconds: 60);
    }

    public override Task<Result<BookingDto.GuestDetail>> ExecuteAsync(
        BookingRequest.GuestDetailByToken req,
        CancellationToken ctx)
    {
        return bookingService.GetGuestDetailByTokenAsync(req, ctx);
    }
}
