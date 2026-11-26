namespace Rise.Shared.VatRates;

public static class VatRateDto
{
    /// <summary>
    /// a VAT rate as shown on the settings page and in the VAT selects
    /// </summary>
    public class Index
    {
        public required int Id { get; init; }
        public required string Name { get; init; }
        public required decimal Percentage { get; init; }
    }
}
