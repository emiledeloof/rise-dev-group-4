using Ardalis.Result;
using Rise.Client.Settings;
using Rise.Client.SocialLinks;
using Rise.Shared.Settings;
using Rise.Shared.SocialLinks;
using Shouldly;

namespace Rise.Client.Components;

public class FooterShould : BunitContext
{
    private readonly FakeSiteSettingsService _siteSettingsService = new();
    private readonly FakeSocialLinkService _socialLinks = new();

    public FooterShould()
    {
        Services.AddSingleton<ISiteSettingsService>(_siteSettingsService);
        Services.AddSingleton<ISocialLinkService>(_socialLinks);
        ComponentFactories.AddStub<LanguageSelector>();
    }

    [Fact]
    public void RenderLegalCinAndAdminLinks()
    {
        var cut = Render<Footer>();

        cut.Find("a[href='/terms']").TextContent.ShouldNotBeNullOrWhiteSpace();
        cut.Find("a[href='/privacy']").TextContent.ShouldNotBeNullOrWhiteSpace();
        cut.Find(".site-footer-meta .site-footer-cin strong").TextContent.ShouldBe("IT090036C2000U5607");
        cut.Find(".site-footer-meta a.site-footer-admin").GetAttribute("href").ShouldBe("/admin");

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

    [Fact]
    public void ShowTheSocialLinksOfTheContentManagerInTheirOrder()
    {
        _socialLinks.Links.Add(FakeSocialLinkService.Link(1, "Instagram", "https://www.instagram.com/stazzu", "api/media/4"));
        _socialLinks.Links.Add(FakeSocialLinkService.Link(2, "LinkedIn", "https://www.linkedin.com/company/stazzu", "api/media/5"));

        var cut = Render<Footer>();

        var links = cut.FindAll(".site-footer-socials a");
        links.Select(a => a.GetAttribute("title")).ShouldBe(["Instagram", "LinkedIn"]);
        links[0].GetAttribute("href").ShouldBe("https://www.instagram.com/stazzu");
        links[0].QuerySelector("img")!.GetAttribute("src").ShouldBe("api/media/4");
    }

    [Fact]
    public void OpenASocialLinkInANewTabWithoutGivingItThePage()
    {
        _socialLinks.Links.Add(FakeSocialLinkService.Link(1, "Instagram"));

        var cut = Render<Footer>();

        var link = cut.Find(".site-footer-social");
        link.GetAttribute("target").ShouldBe("_blank");
        link.GetAttribute("rel").ShouldBe("noopener noreferrer");
        link.GetAttribute("aria-label").ShouldBe("Instagram (opens in a new tab)");
        // only the logo is shown, the name is in the label of the link, so the image itself is decoration
        link.QuerySelector("img")!.GetAttribute("alt").ShouldBe("");
    }

    [Fact]
    public void ShowOnlyTheLogoOfASocialLink()
    {
        _socialLinks.Links.Add(FakeSocialLinkService.Link(1, "Instagram"));

        var cut = Render<Footer>();

        var link = cut.Find(".site-footer-social");
        link.TextContent.Trim().ShouldBeEmpty();
        link.Children.ShouldHaveSingleItem().TagName.ShouldBe("IMG");
    }

    [Fact]
    public void ShowNoSocialsWhenNoneWereAdded()
    {
        var cut = Render<Footer>();

        cut.FindAll(".site-footer-socials").ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheFooterWhenTheSocialLinksCannotBeLoaded()
    {
        _socialLinks.IndexAnswer = Result.Error("network down");

        var cut = Render<Footer>();

        cut.FindAll(".site-footer-socials").ShouldBeEmpty();
        cut.Find(".site-footer-cin strong").TextContent.ShouldBe("IT090036C2000U5607");
    }
}
