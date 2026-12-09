namespace Rise.Shared.Bookings;

/// <summary>
/// Contains requests for booking payment operations.
/// </summary>
public static partial class BookingRequest
{
    /// <summary>
    /// Requests a Stripe Checkout Session for an existing booking.
    /// </summary>
    // ! the link token and the email prove the caller is the guest, like every anonymous access to a booking (docs/GDPR.md),
    // a booking id can be guessed (1, 2, 3...); the same request and rules as GuestDetail so the two never drift apart
    public sealed class CreateCheckoutSession : GuestDetail
    {
        /// <summary>
        /// token and email are checked the same way as when the guest opens the booking, the service answers NotFound when they don't match
        /// </summary>
        public new class Validator : AbstractValidator<CreateCheckoutSession>
        {
            public Validator()
            {
                Include(new GuestDetail.Validator());
            }
        }
    }
}

/// <summary>
/// Contains responses for booking payment operations.
/// </summary>
public static partial class BookingResponse
{
    /// <summary>
    /// Contains the URL and identifier of a Stripe Checkout Session.
    /// </summary>
    public sealed class CheckoutSession
    {
        /// <summary>
        /// Gets or sets the URL where the customer should complete payment.
        /// </summary>
        public required string CheckoutUrl { get; init; }

        /// <summary>
        /// Gets or sets the Stripe Checkout Session identifier.
        /// </summary>
        public required string SessionId { get; init; }
    }
}
