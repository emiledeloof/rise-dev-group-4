using Ardalis.Result;
using Rise.Client.Rates;
using Rise.Client.VatRates;
using Rise.Shared.Identity;
using Rise.Shared.RatePricing;
using Rise.Shared.Settings;
using Rise.Shared.VatRates;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Settings;

/// <summary>
/// tests for the admin general settings page, see Settings/GeneralSettings.razor
/// </summary>
public class GeneralSettingsPageShould : BunitContext
{
    private readonly FakeRatePricingService _ratePricingService = new();

    public GeneralSettingsPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IRatePricingService>(_ratePricingService);
        Services.AddSingleton<IVatRateService>(new FakeVatRateService());
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ShowTheSavedSettings()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = true,
            VatPercentage = 10m,
            MaxBookingNights = 14,
        });

        var cut = Render<GeneralSettings>();

        cut.Find("#settings-vat-enabled").HasAttribute("checked").ShouldBeTrue();
        cut.Find("#settings-vat-percentage").GetAttribute("value").ShouldBe("10");
        cut.Find("#settings-max-booking-nights").GetAttribute("value").ShouldBe("14");
    }

    [Fact]
    public void ExplainThatManualBookingsAreNotLimited()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-max-booking-nights-info").TextContent.ShouldContain("Manual bookings created by an administrator are not limited");
    }

    [Fact]
    public void SaveTheVatAndTheMaxBookingLength()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-vat-enabled").Change(true);
        cut.Find("#settings-vat-percentage").Change("22");
        cut.Find("#settings-max-booking-nights").Change("21");
        cut.Find("form").Submit();

        _ratePricingService.GeneralSettingsRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.IsVatEnabled.ShouldBeTrue();
            request.VatPercentage.ShouldBe(22m);
            request.MaxBookingNights.ShouldBe(21);
        });
        cut.Find(".notification.is-success").TextContent.ShouldBe("General settings saved.");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("366")]
    public void NotSaveAMaxBookingLengthOutOfRange(string nights)
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-max-booking-nights").Change(nights);
        cut.Find("form").Submit();

        _ratePricingService.GeneralSettingsRequests.ShouldBeEmpty();
        cut.Markup.ShouldContain("Maximum booking length must be between 1 and 365 nights.");
    }

    [Fact]
    public void ShowAnErrorWhenTheSettingsCannotBeLoaded()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Error("down");

        var cut = Render<GeneralSettings>();

        cut.Find(".notification.is-danger").TextContent.ShouldBe("The general settings could not be loaded.");
        cut.FindAll("form").ShouldBeEmpty();
    }
}
