using Rise.Client.Common;
using Rise.Shared.VatRates;

namespace Rise.Client.VatRates;

/// <summary>
/// helpers for the VAT selects, the options are the managed VAT rates
/// </summary>
public static class VatRateOptions
{
    /// <summary>
    /// the standard rate, the highest one, picked when a form starts empty
    /// </summary>
    public static decimal Default(IReadOnlyList<VatRateDto.Index> rates)
        => rates.Count == 0 ? 0m : rates.Max(x => x.Percentage);

    /// <summary>
    /// the pct as the matching option writes it, a select only selects an option with the same text, 22 is not 22.00
    /// </summary>
    public static decimal Match(IReadOnlyList<VatRateDto.Index> rates, decimal percentage)
        => rates.FirstOrDefault(x => x.Percentage == percentage)?.Percentage ?? percentage;

    /// <summary>
    /// true when the pct is not one of the rates anymore, eg a line of an old bill
    /// </summary>
    public static bool IsRemoved(IReadOnlyList<VatRateDto.Index> rates, decimal percentage)
        => rates.All(x => x.Percentage != percentage);

    /// <summary>
    /// option text, eg "22% · Aliquota ordinaria"
    /// </summary>
    public static string Label(VatRateDto.Index rate)
        => $"{Format.Percent(rate.Percentage)} · {rate.Name}";
}
