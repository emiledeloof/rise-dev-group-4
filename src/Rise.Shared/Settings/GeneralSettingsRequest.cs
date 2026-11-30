namespace Rise.Shared.Settings;

public static class GeneralSettingsRequest
{
    public class Update
    {
        // same limits as the domain, shared cannot reference domain so they are repeated here
        public const int MinBookingNights = 1;
        public const int MaxBookingNightsLimit = 365;
        public const int MinBookingWindowMonths = 1;
        public const int MaxBookingWindowMonthsLimit = 36;

        public bool IsVatEnabled { get; set; }
        public decimal VatPercentage { get; set; }

        /// <summary>
        /// longest stay a guest can book on the website, manual bookings of an admin are not limited
        /// </summary>
        public int MaxBookingNights { get; set; } = 30;

        /// <summary>
        /// how many months ahead a guest can book on the website, manual bookings of an admin are not limited
        /// </summary>
        public int BookingWindowMonths { get; set; } = 12;

        public class Validator : AbstractValidator<Update>
        {
            public Validator()
            {
                RuleFor(settings => settings.VatPercentage)
                    .InclusiveBetween(0m, 100m)
                    .WithMessage("VAT percentage must be between 0 and 100%.")
                    .PrecisionScale(5, 2, true)
                    .WithMessage("VAT percentage can have at most 2 decimal places.");

                RuleFor(settings => settings.MaxBookingNights)
                    .InclusiveBetween(MinBookingNights, MaxBookingNightsLimit)
                    .WithMessage($"Maximum booking length must be between {MinBookingNights} and {MaxBookingNightsLimit} nights.");

                RuleFor(settings => settings.BookingWindowMonths)
                    .InclusiveBetween(MinBookingWindowMonths, MaxBookingWindowMonthsLimit)
                    .WithMessage($"Booking window must be between {MinBookingWindowMonths} and {MaxBookingWindowMonthsLimit} months.");
            }
        }
    }
}
