using Rise.Domain.ExtraServices;
using Shouldly;
using Xunit;

namespace Rise.Domain.Tests.ExtraServices;

public class ExtraServiceShould
{
    [Fact]
    public void BeCreatedWithValidData()
    {
        var service = new ExtraService(
            "  Breakfast  ",
            15.50m,
            ChargeCadence.PerNight,
            isPerPerson: true,
            "Fresh buffet");

        service.Name.ShouldBe("Breakfast");
        service.Price.ShouldBe(15.50m);
        service.Cadence.ShouldBe(ChargeCadence.PerNight);
        service.IsPerPerson.ShouldBeTrue();
        service.Description.ShouldBe("Fresh buffet");
        service.IsActive.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ThrowWhenNameIsNullOrWhitespace(string? invalidName)
    {
        Action act = () => new ExtraService(invalidName!, 10m);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void ThrowWhenPriceIsNegative()
    {
        Action act = () => new ExtraService("Parking", -5m);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void AllowZeroPrice()
    {
        var service = new ExtraService("Free Wi-Fi", 0m);

        service.Price.ShouldBe(0m);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void StoreEmptyDescriptionAsNull(string? description)
    {
        var service = new ExtraService("Cleaning", 30m, description: description);

        service.Description.ShouldBeNull();
    }

    [Fact]
    public void UpdateFieldsCorrectly()
    {
        var service = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, true);

        service.Update("Luxury Breakfast", 20m, ChargeCadence.Once, false, "Champagne breakfast", 10m);

        service.Name.ShouldBe("Luxury Breakfast");
        service.Price.ShouldBe(20m);
        service.Cadence.ShouldBe(ChargeCadence.Once);
        service.IsPerPerson.ShouldBeFalse();
        service.Description.ShouldBe("Champagne breakfast");
        service.VatPercentage.ShouldBe(10m);
    }

    [Fact]
    public void UseTheStandardItalianVatByDefault()
    {
        var service = new ExtraService("Parking", 10m);

        service.VatPercentage.ShouldBe(22m);
    }

    [Fact]
    public void KeepItsOwnVatPercentage()
    {
        var service = new ExtraService("Breakfast", 15m, vatPercentage: 10m);

        service.VatPercentage.ShouldBe(10m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    public void RejectAVatPercentageOutside0To100(decimal vatPercentage)
    {
        Action act = () => new ExtraService("Breakfast", 15m, vatPercentage: vatPercentage);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void ActivateAndDeactivate()
    {
        var service = new ExtraService("Sauna", 25m);
        service.IsActive.ShouldBeTrue();

        service.Deactivate();
        service.IsActive.ShouldBeFalse();

        service.Activate();
        service.IsActive.ShouldBeTrue();
    }
    [Fact]
    public void UpdateATranslationInPlaceAndRemoveItWhenItsTextsAreEmpty()
    {
        var service = new ExtraService("Breakfast", 15m);
        service.SetTranslation("nl", " Ontbijt ", null);
        var row = service.Translations.ShouldHaveSingleItem();
        row.Name.ShouldBe("Ontbijt");

        service.SetTranslation("nl", "Ontbijtbuffet", "Op het terras.");
        service.Translations.ShouldHaveSingleItem().ShouldBeSameAs(row);
        row.Description.ShouldBe("Op het terras.");

        service.SetTranslation("nl", " ", null);
        service.Translations.ShouldBeEmpty();
    }

    [Fact]
    public void RefuseALanguageTheSiteDoesNotSupport()
        => Should.Throw<ArgumentException>(() => new ExtraService("Breakfast", 15m).SetTranslation("es", "Desayuno", null));
}
