using Ardalis.Result;
using Rise.Client.Common;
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
    private readonly FakeSiteSettingsService _siteSettingsService = new();
    private readonly ToastService _toasts = new();

    public GeneralSettingsPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IRatePricingService>(_ratePricingService);
        Services.AddSingleton<IVatRateService>(new FakeVatRateService());
        Services.AddSingleton<ISiteSettingsAdminService>(_siteSettingsService);
        Services.AddSingleton(_toasts);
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
            BookingWindowMonths = 6,
        });

        var cut = Render<GeneralSettings>();

        cut.Find("#settings-vat-enabled").HasAttribute("checked").ShouldBeTrue();
        cut.Find("#settings-vat-percentage").GetAttribute("value").ShouldBe("10");
        cut.Find("#settings-max-booking-nights").GetAttribute("value").ShouldBe("14");
        cut.Find("#settings-booking-window-months").GetAttribute("value").ShouldBe("6");
    }

    [Fact]
    public void ExplainThatManualBookingsAreNotLimited()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-max-booking-nights-info").TextContent.ShouldContain("Manual bookings created by an administrator are not limited");
        cut.Find("#settings-booking-window-months-info").TextContent.ShouldContain("Manual bookings created by an administrator are not limited");
    }

    [Fact]
    public void SaveTheVatAndTheBookingLimits()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-vat-enabled").Change(true);
        cut.Find("#settings-vat-percentage").Change("22");
        cut.Find("#settings-max-booking-nights").Change("21");
        cut.Find("#settings-booking-window-months").Change("18");
        cut.Find("form").Submit();

        _ratePricingService.GeneralSettingsRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.IsVatEnabled.ShouldBeTrue();
            request.VatPercentage.ShouldBe(22m);
            request.MaxBookingNights.ShouldBe(21);
            request.BookingWindowMonths.ShouldBe(18);
        });
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("General settings saved.");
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
    public void StartWithAOneYearBookingWindow()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-booking-window-months").GetAttribute("value").ShouldBe("12");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("37")]
    public void NotSaveABookingWindowOutOfRange(string months)
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-booking-window-months").Change(months);
        cut.Find("form").Submit();

        _ratePricingService.GeneralSettingsRequests.ShouldBeEmpty();
        cut.Markup.ShouldContain("Booking window must be between 1 and 36 months.");
    }

    [Fact]
    public void ShowAnErrorWhenTheSettingsCannotBeLoaded()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Error("down");

        var cut = Render<GeneralSettings>();

        cut.Find(".inline-alert.is-error").TextContent.Trim().ShouldBe("The general settings could not be loaded.");
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void DisplayCurrentCinOnLoad()
    {
        _siteSettingsService.Cin = "IT090036C2000U5607";

        var cut = Render<GeneralSettings>();

        cut.Find("#settings-cin").GetAttribute("value").ShouldBe("IT090036C2000U5607");
        cut.Find("label[for='settings-cin'] span").TextContent.ShouldBe("CIN");
    }

    [Fact]
    public void ShowAnErrorWhenCinCannotBeLoaded()
    {
        _siteSettingsService.GetAnswer = Result.Error("unavailable");

        var cut = Render<GeneralSettings>();

        cut.Find(".settings-card-spaced .inline-alert.is-error").TextContent.Trim().ShouldBe("CIN could not be loaded.");
    }

    [Fact]
    public void SaveUpdatedAndTrimmedCin()
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-cin").Change("  IT090036C2000NEW01  ");
        cut.Find("#cin-settings-form").Submit();

        var request = _siteSettingsService.LastUpdate.ShouldNotBeNull();
        request.Cin.ShouldBe("  IT090036C2000NEW01  ");
        _siteSettingsService.Cin.ShouldBe("IT090036C2000NEW01");
        cut.Find("#settings-cin").GetAttribute("value").ShouldBe("IT090036C2000NEW01");
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("CIN saved.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NotSubmitWhenCinIsBlank(string cin)
    {
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-cin").Change(cin);
        cut.Find("#cin-settings-form").Submit();

        _siteSettingsService.LastUpdate.ShouldBeNull();
        cut.Find("#cin-settings-form .help.is-danger").TextContent.ShouldContain("CIN is required.");
    }

    [Fact]
    public void ShowServerErrorWhenCinSaveFails()
    {
        _siteSettingsService.UpdateAnswer = Result.Error("Server rejected CIN.");
        var cut = Render<GeneralSettings>();

        cut.Find("#settings-cin").Change("IT090036C2000FAIL");
        cut.Find("#cin-settings-form").Submit();

        cut.Find(".settings-card-spaced .inline-alert.is-error").TextContent.Trim().ShouldBe("Server rejected CIN.");
    }
}
