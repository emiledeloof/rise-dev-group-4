using Shouldly;

namespace Rise.Client.Layout;

/// <summary>
/// bUnit tests for <see cref="Footer"/> verifying grouped legal, social, CIN, and admin links.
/// </summary>
public class FooterShould : BunitContext
{
    public FooterShould()
    {
        ComponentFactories.AddStub<LanguageSelector>();
    }

    [Fact]
    public void RenderLegalSocialCinAndDiscreetAdminLinks()
    {
        var cut = Render<Footer>();

        cut.FindAll(".site-footer-left a")
            .Select(a => a.GetAttribute("href"))
            .ShouldBe(["/terms", "/privacy"]);

        cut.FindAll(".site-footer-socials a")
            .Select(a => a.TextContent.Trim())
            .ShouldBe(["Facebook", "Instagram", "TikTok"]);

        cut.Find(".site-footer-meta .site-footer-cin strong")
            .TextContent.ShouldBe("IT090036C2000U5607");

        var adminLink = cut.Find(".site-footer-meta a.site-footer-admin");
        adminLink.GetAttribute("href").ShouldBe("/admin");
        adminLink.TextContent.Trim().ShouldBe("Admin");
    }
}
