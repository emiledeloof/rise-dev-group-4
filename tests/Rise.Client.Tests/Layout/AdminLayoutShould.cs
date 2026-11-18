using Microsoft.AspNetCore.Components;
using Shouldly;

namespace Rise.Client.Layout;

public class AdminLayoutShould : BunitContext
{
    private IRenderedComponent<AdminLayout> RenderLayout()
        => Render<AdminLayout>(p => p.Add(x => x.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

    [Fact]
    public void LinkToTheLogoutPage()
    {
        var cut = RenderLayout();

        var logout = cut.Find(".admin-logout");
        logout.GetAttribute("href").ShouldBe("/logout");
        logout.TextContent.Trim().ShouldBe("Log out");
    }

    [Fact]
    public void KeepTheLinkBackToTheSite()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-back").Select(a => a.GetAttribute("href")).ShouldBe(["/", "/admin/change-password", "/logout"]);
    }

    [Fact]
    public void GroupTheMenuByTheme()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title").Select(x => x.TextContent.Trim()).ShouldBe(["Reservations", "Accommodation", "Pricing"]);
        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(10);
    }

    [Fact]
    public void FoldAGroupWhenClickingItsTitle()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(7);
        cut.FindAll(".admin-nav-title")[0].GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public void OpenAFoldedGroupAgain()
    {
        var cut = RenderLayout();
        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(10);
    }
}
