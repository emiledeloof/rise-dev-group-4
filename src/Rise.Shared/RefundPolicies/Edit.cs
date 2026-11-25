using FluentValidation;

namespace Rise.Shared.RefundPolicies;

public static partial class RefundPolicyRequest
{
    /// <summary>
    /// changed policy, every rate using it follows, existing bookings keep their own copy
    /// </summary>
    public class Edit : Form
    {
        public int Id { get; set; }

        public class Validator : FormValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.Id).GreaterThan(0).WithMessage("Valid policy ID is required.");
            }
        }
    }
}
