using Rise.Domain.Settings;

namespace Rise.Domain.Tests.Settings;

/// <summary>
/// tests for <see cref="VatRate"/>, a VAT pct the admin allows on the bills
/// </summary>
public class VatRateShould
{
    [Fact]
    public void KeepItsNameAndPercentage()
    {
        var rate = new VatRate("  Aliquota ordinaria ", 22m);

        rate.Name.ShouldBe("Aliquota ordinaria");
        rate.Percentage.ShouldBe(22m);
    }

    [Fact]
    public void Update()
    {
        var rate = new VatRate("Aliquota ridotta", 10m);

        rate.Update("Aliquota ridotta nuova", 11m);

        rate.Name.ShouldBe("Aliquota ridotta nuova");
        rate.Percentage.ShouldBe(11m);
    }

    [Fact]
    public void AllowAnExemptRate()
    {
        new VatRate("Esente", 0m).Percentage.ShouldBe(0m);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    public void RejectAPercentageOutside0To100(decimal percentage)
    {
        Action act = () => new VatRate("Wrong", percentage);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectAnEmptyName(string? name)
    {
        Action act = () => new VatRate(name!, 22m);

        act.ShouldThrow<ArgumentException>();
    }
}
