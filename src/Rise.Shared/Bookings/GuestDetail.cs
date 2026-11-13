namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// A guest looks up their booking, the email address of the booking proves it is theirs.
    /// From the link in the confirmation the id is known, on /booking/details the guest types the booking number.
    /// </summary>
    public sealed class GuestDetail
    {
        /// <summary>
        /// From the url /booking/details/{BookingId}, null when the guest typed the booking number.
        /// </summary>
        public int? BookingId { get; set; }

        /// <summary>
        /// Typed by the guest, eg 20261012-SVM-000042, only used when <see cref="BookingId"/> is null.
        /// </summary>
        public string? BookingNumber { get; set; }

        /// <summary>
        /// Sent in the body and not in the url, so it doesn't end up in logs or the browser history.
        /// </summary>
        public string Email { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GuestDetail>
        {
            public Validator()
            {
                RuleFor(x => x.BookingNumber)
                    .NotEmpty()
                    .WithMessage("Please enter your booking number.")
                    .MaximumLength(20)
                    .When(x => x.BookingId is null);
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
