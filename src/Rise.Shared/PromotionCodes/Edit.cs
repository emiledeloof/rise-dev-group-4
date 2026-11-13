using FluentValidation;

namespace Rise.Shared.PromotionCodes;

public static partial class PromotionCodeRequest
{
    /// <summary>
    /// Request to update an existing promotion code.
    /// </summary>
    public class Edit : Form
    {
        public int Id { get; set; }

        public class Validator : AbstractValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.Id)
                    .GreaterThan(0)
                    .WithMessage("Valid promotion code ID is required.");

                RuleFor(x => x.Code)
                    .NotEmpty()
                    .WithMessage("Code is required.")
                    .Matches("^[A-Za-z0-9_-]+$")
                    .WithMessage("Code may contain only letters, numbers, hyphens and underscores.")
                    .MaximumLength(50)
                    .WithMessage("Code cannot exceed 50 characters.");

                RuleFor(x => x.Value)
                    .GreaterThan(0)
                    .WithMessage("Value must be greater than 0.")
                    .LessThanOrEqualTo(100_000)
                    .WithMessage("Value cannot exceed 100,000.");

                RuleFor(x => x.Value)
                    .LessThanOrEqualTo(100)
                    .When(x => x.DiscountType == PromotionCodeDiscountType.Percentage)
                    .WithMessage("A percentage discount cannot exceed 100.");

                RuleFor(x => x.ValidFrom)
                    .NotNull()
                    .WithMessage("A start date is required.");

                RuleFor(x => x.ValidTo)
                    .NotNull()
                    .WithMessage("An end date is required.");

                RuleFor(x => x.ValidTo)
                    .GreaterThanOrEqualTo(x => x.ValidFrom!.Value)
                    .When(x => x.ValidFrom.HasValue && x.ValidTo.HasValue)
                    .WithMessage("End date must be on or after the start date.");

                RuleFor(x => x.EmailRestriction)
                    .MaximumLength(320)
                    .WithMessage("Email restriction cannot exceed 320 characters.")
                    .EmailAddress()
                    .WithMessage("'{PropertyValue}' is not a valid email address.")
                    .When(x => !string.IsNullOrWhiteSpace(x.EmailRestriction));

                RuleFor(x => x.DiscountType)
                    .IsInEnum();

                RuleFor(x => x.AppliesTo)
                    .IsInEnum();
            }
        }
    }
}

