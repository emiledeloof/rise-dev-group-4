using Rise.Domain.Settings;
using Rise.Persistence;

namespace Rise.Services.Tests.Fakers;

/// <summary>
/// the Italian VAT rates the migration adds, respawn empties the table before each test so a test adds them again
/// </summary>
public static class VatRateSeed
{
    public static void AddItalianVatRates(this ApplicationDbContext dbContext)
        => dbContext.VatRates.AddRange(
            new VatRate("Aliquota ordinaria", 22m),
            new VatRate("Aliquota ridotta", 10m),
            new VatRate("Aliquota ridotta", 5m),
            new VatRate("Aliquota minima", 4m),
            new VatRate("Esente", 0m));
}
