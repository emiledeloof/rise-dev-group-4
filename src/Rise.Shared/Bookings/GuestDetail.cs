using Destructurama.Attributed;

namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// The guest opens the link from the confirmation, /booking/details/{BookingNumber}/{Signature},
    /// and types the email address they booked with to prove the booking is theirs.
    /// Every later guest action (eg cancel) sends these 3 again, the server checks them on each request.
    /// </summary>
    public sealed class GuestDetail
    {
        /// <summary>
        /// From the link, not secret on its own.
        /// </summary>
        public string BookingNumber { get; set; } = string.Empty;

        /// <summary>
        /// From the link, 32 hex chars the server signed, the secret part of the link.
        /// Masked in the logs: GlobalRequestLogger writes every request body at debug level.
        /// </summary>
        [LogMasked]
        public string Signature { get; set; } = string.Empty;

        /// <summary>
        /// Typed by the guest, sent in the body and not in the url, so it doesn't end up in the browser history.
        /// Masked in the logs, it's personal data and the second half of the check.
        /// </summary>
        [LogMasked]
        public string Email { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GuestDetail>
        {
            public Validator()
            {
                RuleFor(x => x.BookingNumber).NotEmpty().MaximumLength(20);
                RuleFor(x => x.Signature).NotEmpty().Length(32);
                RuleFor(x => x.Email)
                    .NotEmpty()
                    .WithMessage("Please enter your email address.")
                    .EmailAddress()
                    .WithMessage("Please enter a valid email address.")
                    .MaximumLength(250);
            }
        }
    }
}
