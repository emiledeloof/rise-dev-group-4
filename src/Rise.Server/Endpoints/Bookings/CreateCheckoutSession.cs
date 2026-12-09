using Rise.Shared.Bookings;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Creates a Stripe Checkout Session for a booking, public: the link token and the email of the booking in the body prove the guest.
/// </summary>
public sealed class CreateCheckoutSession(IBookingService bookingService)
    : Endpoint<BookingRequest.CreateCheckoutSession, Result<BookingResponse.CheckoutSession>>
{
    public override void Configure()
    {
        // ! no booking id and no token in the url: the id can be guessed, the token would end up in the logs and traces
        Post("/api/bookings/checkout-session");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<BookingResponse.CheckoutSession>> ExecuteAsync(
        BookingRequest.CreateCheckoutSession request,
        CancellationToken cancellationToken)
    {
        return bookingService.CreateCheckoutSessionAsync(request, cancellationToken);
    }
}
