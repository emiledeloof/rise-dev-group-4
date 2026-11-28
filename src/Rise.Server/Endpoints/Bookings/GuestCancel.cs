using Rise.Shared.Bookings;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// The guest cancels rooms of their booking, guests have no account, so the link and the email are the proof like in <see cref="GuestDetail"/>.
/// </summary>
public sealed class GuestCancel(IBookingService bookingService)
    : Endpoint<BookingRequest.GuestCancel, Result<BookingDto.GuestDetail>>
{
    public override void Configure()
    {
        Post("/api/bookings/guest-cancel");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<BookingDto.GuestDetail>> ExecuteAsync(
        BookingRequest.GuestCancel req,
        CancellationToken ctx)
    {
        return bookingService.GuestCancelAsync(req, ctx);
    }
}
