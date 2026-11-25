using FluentValidation;

namespace Rise.Shared.RefundPolicies;

/// <summary>
/// requests sent by the admin policies page
/// </summary>
public static partial class RefundPolicyRequest
{
    /// <summary>
    /// fields shared by the create and edit form, the client rules by default
    /// </summary>
    public abstract class Form
    {
        public string Name { get; set; } = string.Empty;

        // 100 pct refund up to this nb of days before arrival
        public int FullRefundDays { get; set; } = 30;

        // partial refund up to this nb of days before arrival, nothing after
        public int PartialRefundDays { get; set; } = 7;

        // pct refunded in the partial period, eg 50
        public int PartialRefundPercent { get; set; } = 50;
    }

    /// <summary>
    /// rules checked on the client for feedback, then again on the server by fastendpoints
    /// </summary>
    public abstract class FormValidator<TForm> : AbstractValidator<TForm> where TForm : Form
    {
        protected FormValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("Policy name is required.")
                .MaximumLength(100)
                .WithMessage("Policy name cannot exceed 100 characters.");

            RuleFor(x => x.PartialRefundPercent)
                .InclusiveBetween(0, 100)
                .WithMessage("The partial refund must be between 0 and 100%.");

            // * eg 30 days at 100 pct then 7 days at 50 pct, never the other way round
            RuleFor(x => x.FullRefundDays)
                .GreaterThan(x => x.PartialRefundDays)
                .WithMessage("The full refund period must be longer than the partial one.");

            RuleFor(x => x.PartialRefundDays)
                .GreaterThanOrEqualTo(0)
                .WithMessage("The number of days can't be negative.");
        }
    }

    /// <summary>
    /// new policy, the name must not be used yet
    /// </summary>
    public class Create : Form
    {
        public class Validator : FormValidator<Create>
        {
        }
    }
}

public static partial class RefundPolicyResponse
{
    /// <summary>
    /// only what the page needs after a create, it reloads the list anyway
    /// </summary>
    public class Create
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
    }
}
