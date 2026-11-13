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

        public class Validator : FormValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.Id)
                    .GreaterThan(0)
                    .WithMessage("Valid promotion code ID is required.");
            }
        }
    }
}
