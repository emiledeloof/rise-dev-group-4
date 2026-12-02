using Rise.Domain.Settings;

namespace Rise.Domain.Tests.Settings;

/// <summary>
/// tests for <see cref="GeneralSettings"/>, the vat used by every price of the site
/// </summary>
public class GeneralSettingsShould
{
    [Fact]
    public void BeTheOnlyRowOfItsTable()
    {
        var settings = new GeneralSettings(true, 10m);

        // * the services always read the row with this id
        settings.Id.ShouldBe(GeneralSettings.SingletonId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(100)]
    public void AcceptAVatPercentageFromZeroToHundred(decimal vatPercentage)
    {
        var settings = new GeneralSettings(true, vatPercentage);

        settings.VatPercentage.ShouldBe(vatPercentage);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    public void RefuseAVatPercentageOutOfRange(decimal vatPercentage)
    {
        Action act = () => new GeneralSettings(true, vatPercentage);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseAnUpdateOutOfRange()
    {
        var settings = new GeneralSettings(true, 10m);

        Action act = () => settings.Update(true, 150m);

        act.ShouldThrow<ArgumentException>();
        settings.VatPercentage.ShouldBe(10m);
    }

    [Fact]
    public void ChangeBothValuesOnUpdate()
    {
        var settings = new GeneralSettings(false, 0m);

        settings.Update(true, 22m);

        settings.IsVatEnabled.ShouldBeTrue();
        settings.VatPercentage.ShouldBe(22m);
    }

    [Fact]
    public void StartWithDefaultCin()
    {
        var settings = new GeneralSettings(false, 0m);

        settings.Cin.ShouldBe(GeneralSettings.DefaultCin);
    }

    [Fact]
    public void TrimAndUpdateCinWithoutChangingVatSettings()
    {
        var settings = new GeneralSettings(true, 10m);

        settings.UpdateCin("  IT090036C2000NEW12  ");

        settings.Cin.ShouldBe("IT090036C2000NEW12");
        settings.IsVatEnabled.ShouldBeTrue();
        settings.VatPercentage.ShouldBe(10m);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RefuseBlankCinOnUpdate(string cin)
    {
        var settings = new GeneralSettings(false, 0m);

        Action act = () => settings.UpdateCin(cin);

        act.ShouldThrow<ArgumentException>();
        settings.Cin.ShouldBe(GeneralSettings.DefaultCin);
    }

    [Fact]
    public void RefuseCinExceedingMaxLength()
    {
        var settings = new GeneralSettings(false, 0m);
        var tooLong = new string('A', GeneralSettings.MaxCinLength + 1);

        Action act = () => settings.UpdateCin(tooLong);

        act.ShouldThrow<ArgumentException>();
        settings.Cin.ShouldBe(GeneralSettings.DefaultCin);
    }

    [Fact]
    public void LimitStaysToThirtyNightsByDefault()
    {
        var settings = new GeneralSettings(false, 0m);

        settings.MaxBookingNights.ShouldBe(GeneralSettings.DefaultMaxBookingNights);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(365)]
    public void AcceptAMaxBookingLengthFromOneToAYear(int maxBookingNights)
    {
        var settings = new GeneralSettings(false, 0m);

        settings.ChangeMaxBookingNights(maxBookingNights);

        settings.MaxBookingNights.ShouldBe(maxBookingNights);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public void RefuseAMaxBookingLengthOutOfRange(int maxBookingNights)
    {
        var settings = new GeneralSettings(false, 0m, 14);

        Action act = () => settings.ChangeMaxBookingNights(maxBookingNights);

        act.ShouldThrow<ArgumentException>();
        settings.MaxBookingNights.ShouldBe(14);
    }

    [Fact]
    public void LetGuestsBookOneYearAheadByDefault()
    {
        var settings = new GeneralSettings(false, 0m);

        settings.BookingWindowMonths.ShouldBe(12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(36)]
    public void AcceptABookingWindowFromOneToThirtySixMonths(int months)
    {
        var settings = new GeneralSettings(false, 0m);

        settings.ChangeBookingWindowMonths(months);

        settings.BookingWindowMonths.ShouldBe(months);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    public void RefuseABookingWindowOutOfRange(int months)
    {
        var settings = new GeneralSettings(false, 0m, bookingWindowMonths: 6);

        Action act = () => settings.ChangeBookingWindowMonths(months);

        act.ShouldThrow<ArgumentException>();
        settings.BookingWindowMonths.ShouldBe(6);
    }
}
