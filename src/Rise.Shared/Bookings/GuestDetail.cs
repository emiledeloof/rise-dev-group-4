namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// A guest looks up their booking by its booking number, the email address of the booking proves it is theirs.
    /// The number comes from the link in the confirmation, /booking/details/{BookingNumber}, or the guest types it on /booking/details.
    /// </summary>
    public sealed class GuestDetail
    {
        /// <summary>
        /// eg 20261012-SVM-000042, the guest may type it in lowercase or with spaces, the server normalises it.
        /// </summary>
        public string BookingNumber { get; set; } = string.Empty;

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
                    .MaximumLength(20);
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
