using Rise.Shared.Rooms;
namespace Rise.Shared.RatePricing;

/// <summary>
/// requests sent by the admin pricing page
/// </summary>
public static partial class RatePricingRequest
{
    /// <summary>
    /// new price of one rate, sent when the admin clicks save
    /// </summary>
    public class Edit
    {
        // id of the rate to change, int
        public int RateId { get; set; }

        // new price for 1 night in eur
        public decimal PricePerNight { get; set; }

        public bool IsActive { get; set; } = true;

        // min nb of nights a guest must book
        public int MinNights { get; set; }

        // Null bounds mean the rate has no lower or upper availability limit.
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }

        // true for a refundable rate, false for non-refundable, shared cant see the domain enum
        public bool IsRefundable { get; set; }

        // policy picked in the list of the admin policies page, only used for a refundable rate
        public int? RefundPolicyId { get; set; }

        /// <summary>
        /// IDs of extra services included in this rate package.
        /// null means "don't touch included services", empty means "clear them".
        /// </summary>
        public IEnumerable<int>? IncludedServiceIds { get; set; }

        /// <summary>
        /// name and conditions per language code other than english, empty texts remove the translation
        /// null means "don't touch the translations"
        /// </summary>
        public Dictionary<string, RateDto.Texts>? Translations { get; set; }

        /// <summary>
        /// rules checked on the client for feedback, then again on the server by fastendpoints
        /// </summary>
        public class Validator : AbstractValidator<Edit>
        {
            public Validator()
            {
                // a real rate is always picked
                RuleFor(r => r.RateId).GreaterThan(0);

                // * max 2 decimals, same precision as the db column
                RuleFor(x => x.PricePerNight)
                    .GreaterThan(0)
                    .WithMessage("The price per night must be more than 0.")
                    .PrecisionScale(18, 2, true)
                    .WithMessage("The price can have at most 2 decimals.");

                RuleFor(x => x.MinNights)
                    .GreaterThan(0)
                    .WithMessage("A stay must be at least 1 night.");

                RuleFor(x => x.Translations)
                    .Must(RateDto.Texts.AllFit)
                    .WithMessage("A translation is too long or not a language of the site: name 100, conditions 500 characters at most.");

                RuleFor(x => x.EndDate)
                    .Must((request, endDate) =>
                        request.StartDate is null ||
                        endDate is null ||
                        request.StartDate.Value < endDate.Value)
                    .WithMessage("Start date must be before end date.");

                // ! a refundable rate needs the policy that holds its refund rules
                RuleFor(x => x.RefundPolicyId)
                    .NotNull()
                    .WithMessage("Select a refund policy.")
                    .GreaterThan(0)
                    .WithMessage("Select a refund policy.")
                    .When(x => x.IsRefundable);
            }
        }
    }
}
