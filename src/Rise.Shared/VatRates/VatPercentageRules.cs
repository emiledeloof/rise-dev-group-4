using FluentValidation;

namespace Rise.Shared.VatRates;

/// <summary>
/// the format check of a VAT pct, the same for every form
/// the client can't see the managed rates in a validator, so the server checks the pct is one of them
/// </summary>
public static class VatPercentageRules
{
    public static IRuleBuilderOptions<T, decimal> VatPercentage<T>(this IRuleBuilder<T, decimal> rule)
        => rule
            .InclusiveBetween(0m, 100m)
            .WithMessage("The VAT percentage must be between 0 and 100.")
            .PrecisionScale(5, 2, ignoreTrailingZeros: true)
            .WithMessage("The VAT percentage can have at most 2 decimals.");
}
