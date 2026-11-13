namespace Rise.Shared.PromotionCodes;

public static partial class PromotionCodeRequest
{
    private static readonly TimeZoneInfo EstateTimeZone = ResolveEstateTimeZone();

    private static TimeZoneInfo ResolveEstateTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
            }
            catch
            {
                return TimeZoneInfo.Utc;
            }
        }
    }

    /// <summary>
    /// Current date in the estate's timezone (Sardinia - Europe/Rome).
    /// Keeps client and server in sync on what date "today" is regardless of host machine timezone.
    /// </summary>
    public static DateOnly GetCurrentDate() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, EstateTimeZone).DateTime);

    public abstract class Form
    {
        private string _code = string.Empty;
        public string Code
        {
            get => _code;
            set => _code = value?.Trim() ?? string.Empty;
        }

        public PromotionCodeDiscountType DiscountType { get; set; } = PromotionCodeDiscountType.Percentage;
        public decimal Value { get; set; } = 10;
        public DateOnly? ValidFrom { get; set; }
        public DateOnly? ValidTo { get; set; }

        private string? _emailRestriction;
        public string? EmailRestriction
        {
            get => _emailRestriction;
            set => _emailRestriction = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public PromotionCodeAppliesTo AppliesTo { get; set; } = PromotionCodeAppliesTo.NonRefundable;
        public bool IsActive { get; set; } = true;
    }

    public abstract class FormValidator<TForm> : AbstractValidator<TForm> where TForm : Form
    {
        protected FormValidator()
        {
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

    public class Create : Form
    {
        public Create()
        {
            ValidFrom = GetCurrentDate();
            ValidTo = GetCurrentDate().AddMonths(1);
        }

        public class Validator : FormValidator<Create>
        {
            public Validator()
            {
                RuleFor(x => x.ValidFrom)
                    .GreaterThanOrEqualTo(_ => GetCurrentDate())
                    .WithMessage("Start date cannot be in the past.");
            }
        }
    }
}

public enum PromotionCodeDiscountType
{
    Percentage,
    Fixed
}

public enum PromotionCodeAppliesTo
{
    NonRefundable,
    AllRates
}

public static partial class PromotionCodeResponse
{
    public class Create
    {
        public required int Id { get; init; }
        public required string Code { get; init; }
    }
}
