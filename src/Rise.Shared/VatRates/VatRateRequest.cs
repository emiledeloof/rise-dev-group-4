using FluentValidation;

namespace Rise.Shared.VatRates;

/// <summary>
/// requests of the admin VAT rates page
/// </summary>
public static class VatRateRequest
{
    /// <summary>
    /// fields of the create and edit forms
    /// </summary>
    public abstract class Form
    {
        /// <summary>
        /// label, eg "Aliquota ordinaria"
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// VAT pct between 0 and 100
        /// </summary>
        public decimal Percentage { get; set; }
    }

    /// <summary>
    /// rules shared by the create and edit forms, same limits as the VatRate table
    /// </summary>
    // * abstract so fastendpoints only picks the validators of the real requests
    public abstract class FormValidator<TForm> : AbstractValidator<TForm> where TForm : Form
    {
        protected FormValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("A name is required.")
                .MaximumLength(100)
                .WithMessage("The name cannot exceed 100 characters.");

            RuleFor(x => x.Percentage)
                .VatPercentage();
        }
    }

    /// <summary>
    /// new VAT rate
    /// </summary>
    public class Create : Form
    {
        public class Validator : FormValidator<Create>
        {
        }
    }

    /// <summary>
    /// new name and pct of an existing VAT rate
    /// </summary>
    public class Edit : Form
    {
        /// <summary>
        /// id of the rate to change
        /// </summary>
        public int VatRateId { get; set; }

        public class Validator : FormValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.VatRateId).GreaterThan(0);
            }
        }
    }
}

/// <summary>
/// answers of the VAT rate endpoints
/// </summary>
public static class VatRateResponse
{
    /// <summary>
    /// all VAT rates, highest pct first, no paging because there are only a few
    /// </summary>
    public class Index
    {
        public required IReadOnlyList<VatRateDto.Index> VatRates { get; init; }
    }

    /// <summary>
    /// the rate that was just created
    /// </summary>
    public class Create
    {
        public required int Id { get; set; }
    }
}
