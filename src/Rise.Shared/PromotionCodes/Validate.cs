using Destructurama.Attributed;
namespace Rise.Shared.PromotionCodes;

public static partial class PromotionCodeRequest
{
    public class Validate
    {
        public string Code { get; set; } = string.Empty;
        [LogMasked]
        public string? GuestEmail { get; set; }
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public List<RoomSelection> Rooms { get; set; } = [];

        public class RoomSelection
        {
            public int RoomId { get; set; }
            public int RateId { get; set; }
            public decimal? CustomNetPricePerNight { get; set; }
        }

        public class Validator : AbstractValidator<Validate>
        {
            public Validator()
            {
                RuleFor(x => x.Code)
                    .NotEmpty()
                    .WithMessage("Promotion code is required.")
                    .MaximumLength(50);

                RuleFor(x => x.CheckIn)
                    .NotEmpty();

                RuleFor(x => x.CheckOut)
                    .GreaterThan(x => x.CheckIn)
                    .WithMessage("Check-out must be after check-in.");

                RuleFor(x => x.Rooms)
                    .NotEmpty()
                    .WithMessage("Please select at least one room.");

                RuleForEach(x => x.Rooms).ChildRules(room =>
                {
                    room.RuleFor(r => r.CustomNetPricePerNight)
                        .GreaterThan(0m)
                        .WithMessage("The custom net price must be greater than zero.")
                        .PrecisionScale(18, 2, true)
                        .WithMessage("The custom net price can have at most 2 decimal places.")
                        .When(r => r.CustomNetPricePerNight.HasValue);
                });
            }
        }
    }
}

public static partial class PromotionCodeResponse
{
    /// <summary>
    /// Only what the checkout shows, the endpoint is anonymous so the type and value of the code stay on the server.
    /// </summary>
    public class Validate
    {
        public required string Code { get; set; }

        /// <summary>
        /// Discount on the selected rooms, VAT included when VAT applies.
        /// </summary>
        public required decimal DiscountAmount { get; set; }
    }
}
