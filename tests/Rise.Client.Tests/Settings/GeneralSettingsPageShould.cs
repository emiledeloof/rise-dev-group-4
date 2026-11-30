using Ardalis.Result;
using Rise.Shared.Identity;
using Rise.Shared.Settings;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Settings;

/// <summary>
/// bUnit tests for the admin general settings page (<see cref="General"/>).
/// </summary>
public class GeneralSettingsPageShould : BunitContext
{
    private readonly FakeSiteSettingsService _siteSettingsService = new();

    public GeneralSettingsPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<ISiteSettingsAdminService>(_siteSettingsService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void DisplayCurrentCinOnLoad()
    {
        _siteSettingsService.Cin = "IT090036C2000U5607";

        var cut = Render<General>();

        cut.Find("#settings-cin").GetAttribute("value").ShouldBe("IT090036C2000U5607");
        cut.Find("label.settings-field span").TextContent.ShouldBe("CIN");
    }

    [Fact]
    public void ShowAnErrorWhenSettingsCannotBeLoaded()
    {
        _siteSettingsService.GetAnswer = Result.Error("unavailable");

        var cut = Render<General>();

        cut.Find(".notification.is-danger").TextContent.ShouldBe("General settings could not be loaded.");
    }

    [Fact]
    public void SaveUpdatedAndTrimmedCin()
    {
        var cut = Render<General>();

        cut.Find("#settings-cin").Change("  IT090036C2000NEW01  ");
        cut.Find("form").Submit();

        var request = _siteSettingsService.LastUpdate.ShouldNotBeNull();
        request.Cin.ShouldBe("  IT090036C2000NEW01  ");
        _siteSettingsService.Cin.ShouldBe("IT090036C2000NEW01");
        cut.Find("#settings-cin").GetAttribute("value").ShouldBe("IT090036C2000NEW01");
        cut.Find(".notification.is-success").TextContent.ShouldBe("CIN saved.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NotSubmitWhenCinIsBlank(string cin)
    {
        var cut = Render<General>();

        cut.Find("#settings-cin").Change(cin);
        cut.Find("form").Submit();

        _siteSettingsService.LastUpdate.ShouldBeNull();
        cut.Find(".help.is-danger").TextContent.ShouldContain("CIN is required.");
    }

    [Fact]
    public void ShowServerErrorWhenSaveFails()
    {
        _siteSettingsService.UpdateAnswer = Result.Error("Server rejected CIN.");
        var cut = Render<General>();

        cut.Find("#settings-cin").Change("IT090036C2000FAIL");
        cut.Find("form").Submit();

        cut.Find(".notification.is-danger").TextContent.ShouldBe("Server rejected CIN.");
    }
}
