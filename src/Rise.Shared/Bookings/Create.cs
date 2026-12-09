using Destructurama.Attributed;
using Rise.Shared.ExtraServices;
using Rise.Shared.Guests;
using Rise.Shared.Search;

namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// Everything needed to save a booking, sent once when the guest clicks "Pay now".
    /// The server re-checks availability and recalculates the price, the client prices are only for display.
    /// </summary>
    public class Create
    {
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }

        /// <summary>
        /// Nb of guests of the stay, the server checks it against the capacity of the selected rooms.
        /// </summary>
        public int Adults { get; set; } = SearchRequest.StayPeriod.DefaultAdults;

        /// <summary>
        /// Guest details, an existing guest with the same email is reused and updated.
        /// </summary>
        public GuestRequest.Create Guest { get; set; } = new();

        /// <summary>
        /// The selected rooms, each with the rate the guest chose.
        /// </summary>
        public List<RoomSelection> Rooms { get; set; } = [];

        /// <summary>
        /// Optional extras, eg breakfast, only possible together with at least one room.
        /// </summary>
        public List<ExtraSelection> Extras { get; set; } = [];

        /// <summary>
        /// Optional free-text remarks or special requests, max 500 characters.
        /// </summary>
        // ! typed by the guest, can hold health data (GDPR art. 9), never in the logs
        [LogMasked]
        public string? Remarks { get; set; }

        /// <summary>
        /// Max length of <see cref="Source"/>.
        /// </summary>
        public const int SourceMaxLength = 100;

        /// <summary>
        /// Channel through which a manual booking was received (e.g. Phone, E-mail), null for regular website bookings.
        /// </summary>
        public string? Source { get; set; }

        /// <summary>
        /// Payment choice for the booking, one of <see cref="BookingPaymentOptions"/>.
        /// </summary>
        public string PaymentOption { get; set; } = BookingPaymentOptions.Stripe;

        /// <summary>
        /// Optional promotion code applied to this booking.
        /// </summary>
        public string? PromotionCode { get; set; }

        /// <summary>
        /// A room of the booking with its chosen rate and optional admin net price override.
        /// </summary>
        public class RoomSelection
        {
            public int RoomId { get; set; }
            public int RateId { get; set; }

            /// <summary>
            /// Optional custom net price per night (excl. VAT) set by an administrator, null uses the rate's price.
            /// </summary>
            public decimal? CustomNetPricePerNight { get; set; }
        }

        /// <summary>
        /// An extra service with the quantity the guest picked, see <see cref="ExtraServicePricing.MaxQuantity"/>.
        /// </summary>
        public class ExtraSelection
        {
            public int ExtraServiceId { get; set; }
            public int Quantity { get; set; }
        }

        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                // same date rules as SearchRequest.StayPeriod.Validator
                RuleFor(x => x.CheckIn)
                    .NotEmpty()
                    .Must(checkIn => checkIn >= DateOnly.FromDateTime(DateTime.Today))
                    .WithMessage("Check-in can't be in the past.");
                RuleFor(x => x.CheckOut)
                    .GreaterThan(x => x.CheckIn)
                    .WithMessage("Check-out must be after check-in.");

                RuleFor(x => x.Adults)
                    .GreaterThanOrEqualTo(SearchRequest.StayPeriod.MinAdults)
                    .WithMessage($"At least {SearchRequest.StayPeriod.MinAdults} guest is required.");

                RuleFor(x => x.Rooms)
                    .NotEmpty()
                    .WithMessage("Please select at least one room.")
                    .Must(rooms => rooms.Select(r => r.RoomId).Distinct().Count() == rooms.Count)
                    .WithMessage("A room can only be booked once.");
                RuleForEach(x => x.Rooms).ChildRules(room =>
                {
                    room.RuleFor(r => r.RoomId).GreaterThan(0);
                    room.RuleFor(r => r.RateId).GreaterThan(0);
                    room.RuleFor(r => r.CustomNetPricePerNight)
                        .GreaterThan(0m)
                        .WithMessage("The custom net price must be greater than zero.")
                        .PrecisionScale(18, 2, true)
                        .WithMessage("The custom net price can have at most 2 decimal places.")
                        .When(r => r.CustomNetPricePerNight.HasValue);
                });

                // client decision 1/10: an extra can't be booked on its own
                RuleFor(x => x.Extras)
                    .Empty()
                    .When(x => x.Rooms.Count == 0)
                    .WithMessage("Extras can only be added together with a room.");
                RuleFor(x => x.Extras)
                    .Must(extras => extras.Select(e => e.ExtraServiceId).Distinct().Count() == extras.Count)
                    .WithMessage("An extra can only be added once.");
                RuleForEach(x => x.Extras).ChildRules(extra =>
                {
                    extra.RuleFor(e => e.ExtraServiceId).GreaterThan(0);
                    extra.RuleFor(e => e.Quantity)
                        .GreaterThan(0)
                        .WithMessage("The quantity of an extra must be at least 1.");
                });

                RuleFor(x => x.Guest)
                    .NotNull()
                    .SetValidator(new GuestRequest.Create.Validator());

                RuleFor(x => x.Remarks)
                    .MaximumLength(500)
                    .WithMessage("Remarks can't be longer than 500 characters.")
                    .When(x => x.Remarks is not null);

                RuleFor(x => x.Source)
                    .Must(s => s is null || !string.IsNullOrWhiteSpace(s))
                    .WithMessage("Please enter a valid booking source.")
                    .MaximumLength(SourceMaxLength)
                    .WithMessage($"The source can't be longer than {SourceMaxLength} characters.");

                RuleFor(x => x.PaymentOption)
                    .NotEmpty()
                    .Must(p => BookingPaymentOptions.All.Contains(p))
                    .WithMessage("Please choose a valid payment option.");

                RuleFor(x => x.PromotionCode)
                    .MaximumLength(50)
                    .When(x => !string.IsNullOrWhiteSpace(x.PromotionCode));
            }
        }
    }

    /// <summary>
    /// Form model to start a manual booking from the admin booking list, requires the source before proceeding to the search.
    /// </summary>
    public class StartManual
    {
        public string Source { get; set; } = string.Empty;

        public class Validator : AbstractValidator<StartManual>
        {
            public Validator()
            {
                RuleFor(x => x.Source)
                    .NotEmpty()
                    .WithMessage("Please enter the booking source.")
                    .MaximumLength(Create.SourceMaxLength)
                    .WithMessage($"The source can't be longer than {Create.SourceMaxLength} characters.");
            }
        }
    }
}

/// <summary>
/// Payment choices available when completing a booking.
/// </summary>
public static class BookingPaymentOptions
{
    public const string Stripe = "Stripe";
    public const string PayOnSite = "PayOnSite";
    public const string NoPaymentYet = "NoPaymentYet";

    public static readonly IReadOnlyList<string> All = [Stripe, PayOnSite, NoPaymentYet];

    public static string Label(string paymentOption) => paymentOption switch
    {
        Stripe => "Pay with Stripe",
        PayOnSite => "Pay on site",
        NoPaymentYet => "No payment yet",
        _ => paymentOption,
    };
}

public static partial class BookingResponse
{
    public class Create
    {
        public int BookingId { get; set; }
        public string BookingNumber { get; set; } = string.Empty;

        /// <summary>
        /// link token of the booking: a pay on site booking goes to the confirmation with it, a Stripe one starts its payment with it
        /// </summary>
        public string? AccessToken { get; set; }

        /// <summary>
        /// Total of the stay as calculated by the server.
        /// </summary>
        public decimal TotalAmount { get; set; }
    }

    public class Index
    {
        public IEnumerable<BookingDto.Index> Bookings { get; set; } = [];
        public int TotalCount { get; set; }
    }
}
