using Ardalis.Result;
using Rise.Client.Components;
using Rise.Client.Settings;
using Rise.Shared.Settings;
using Shouldly;

namespace Rise.Client.Layout;

/// <summary>
/// bUnit tests for <see cref="Footer"/> verifying dynamic CIN rendering.
/// </summary>
public class FooterShould : BunitContext
{
    private readonly FakeSiteSettingsService _siteSettingsService = new();

    public FooterShould()
    {
        Services.AddSingleton<ISiteSettingsService>(_siteSettingsService);
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<LanguageSelector>();
    }

    [Fact]
    public void DisplayDynamicCinFromSettingsService()
    {
        _siteSettingsService.Cin = "IT090036C2000DYN99";

        var cut = Render<Footer>();

        cut.Find(".site-footer-cin strong").TextContent.ShouldBe("IT090036C2000DYN99");
    }

    [Fact]
    public void KeepDefaultCinWhenSettingsRequestFails()
    {
        _siteSettingsService.GetAnswer = Result.Error("network down");

        var cut = Render<Footer>();

        cut.Find(".site-footer-cin strong").TextContent.ShouldBe("IT090036C2000U5607");
    }
}
