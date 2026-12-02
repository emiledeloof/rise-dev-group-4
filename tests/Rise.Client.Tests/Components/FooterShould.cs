using Ardalis.Result;
using Rise.Client.Settings;
using Rise.Shared.Settings;
using Shouldly;

namespace Rise.Client.Components;

public class FooterShould : BunitContext
{
    private readonly FakeSiteSettingsService _siteSettingsService = new();

    public FooterShould()
    {
        Services.AddSingleton<ISiteSettingsService>(_siteSettingsService);
        ComponentFactories.AddStub<LanguageSelector>();
    }

    [Fact]
    public void RenderLegalSocialCinAndAdminLinks()
    {
        var cut = Render<Footer>();

        cut.Find("a[href='/terms']").TextContent.ShouldNotBeNullOrWhiteSpace();
        cut.Find("a[href='/privacy']").TextContent.ShouldNotBeNullOrWhiteSpace();
        cut.Find(".site-footer-cin strong").TextContent.ShouldBe("IT090036C2000U5607");
        cut.Find("a.site-footer-admin").GetAttribute("href").ShouldBe("/admin");
        cut.FindAll(".site-footer-right a").Select(a => a.TextContent.Trim()).ShouldContain("Facebook");
        cut.FindAll(".site-footer-right a").Select(a => a.TextContent.Trim()).ShouldContain("Instagram");
        cut.FindAll(".site-footer-right a").Select(a => a.TextContent.Trim()).ShouldContain("TikTok");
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
