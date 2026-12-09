using Rise.Shared.Rooms;
using FluentValidation.Validators;

namespace Rise.Shared.Rates;

public static partial class RateRequest
{
    public class Create
    {
        public required string Name { get; set; }
        public required decimal PricePerNight { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Description { get; set; }
        public required string RoomName { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }

        // min nb of nights a guest must book, 1 by default
        public int MinNights { get; set; } = 1;

        // ! non refundable by default, the admin checks the box to make it refundable
        public bool IsRefundable { get; set; }

        // policy picked in the list of the admin policies page, only used for a refundable rate
        public int? RefundPolicyId { get; set; }

        /// <summary>
        /// IDs of extra services included in this rate package.
        /// </summary>
        public IEnumerable<int> IncludedServiceIds { get; set; } = [];

        /// <summary>
        /// name and conditions per language code other than english, empty texts mean no translation
        /// </summary>
        public Dictionary<string, RateDto.Texts> Translations { get; set; } = [];

        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                RuleFor(x => x.Name)
                    .NotEmpty()
                    .WithMessage("Rate name is required.")
                    .MaximumLength(100)
                    .WithMessage("Rate name cannot exceed 100 characters.");

                RuleFor(x => x.PricePerNight)
                    .GreaterThan(0)
                    .WithMessage("Price per night must be greater than 0.")
                    .PrecisionScale(18, 2, true)
                    .WithMessage("Price per night can have at most 2 decimal places.");

                RuleFor(x => x.Description)
                    .NotEmpty()
                    .WithMessage("Cancellation policy / description is required.")
                    .MaximumLength(500)
                    .WithMessage("Cancellation policy / description cannot exceed 500 characters.");

                RuleFor(x => x.RoomName)
                    .NotEmpty()
                    .WithMessage("Select a room type.");

                // same rules as the edit form, RatePricingRequest.Edit
                RuleFor(x => x.MinNights)
                    .GreaterThan(0)
                    .WithMessage("A stay must be at least 1 night.");

                // ! a refundable rate needs the policy that holds its refund rules
                RuleFor(x => x.RefundPolicyId)
                    .NotNull()
                    .WithMessage("Select a refund policy.")
                    .GreaterThan(0)
                    .WithMessage("Select a refund policy.")
                    .When(x => x.IsRefundable);

                RuleFor(x => x.Translations)
                    .Must(RateDto.Texts.AllFit)
                    .WithMessage("A translation is too long or not a language of the site: name 100, conditions 500 characters at most.");

                RuleFor(x => x.EndDate)
                    .Must((request, endDate) =>
                        request.StartDate is null ||
                        endDate is null ||
                        request.StartDate.Value < endDate.Value)
                    .WithMessage("Start date must be before end date.");
            }
        }
    }
}

public static partial class RateResponse
{
    public class Create
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
    }
}