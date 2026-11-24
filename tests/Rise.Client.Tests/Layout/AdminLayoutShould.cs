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

        cut.FindAll(".admin-nav-title").Select(x => x.TextContent.Trim()).ShouldBe(["Reservations", "Accommodation", "Pricing", "Emails"]);
        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(12);
    }

    [Fact]
    public void FoldAGroupWhenClickingItsTitle()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(8);
        cut.FindAll(".admin-nav-title")[0].GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public void OpenAFoldedGroupAgain()
    {
        var cut = RenderLayout();
        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(12);
    }

    [Fact]
    public void StartWithTheMobileMenuClosed()
    {
        var cut = RenderLayout();

        var burger = cut.Find(".admin-burger");
        burger.GetAttribute("aria-expanded").ShouldBe("false");
        burger.GetAttribute("aria-controls").ShouldBe("admin-menu");
        burger.GetAttribute("aria-label").ShouldBe("Open the menu");
        cut.Find("#admin-menu").ClassList.ShouldNotContain("is-open");
    }

    [Fact]
    public void OpenTheMobileMenuWhenClickingTheBurger()
    {
        var cut = RenderLayout();

        cut.Find(".admin-burger").Click();

        cut.Find(".admin-burger").GetAttribute("aria-expanded").ShouldBe("true");
        cut.Find(".admin-burger").GetAttribute("aria-label").ShouldBe("Close the menu");
        cut.Find("#admin-menu").ClassList.ShouldContain("is-open");
    }

    [Fact]
    public void CloseTheMobileMenuWhenClickingTheBurgerAgain()
    {
        var cut = RenderLayout();
        cut.Find(".admin-burger").Click();

        cut.Find(".admin-burger").Click();

        cut.Find(".admin-burger").GetAttribute("aria-expanded").ShouldBe("false");
        cut.Find("#admin-menu").ClassList.ShouldNotContain("is-open");
    }

    [Fact]
    public void CloseTheMobileMenuAfterNavigating()
    {
        var cut = RenderLayout();
        cut.Find(".admin-burger").Click();

        // ? bunit does not follow a click on a link, navigating by code fires the same event
        Services.GetRequiredService<NavigationManager>().NavigateTo("/admin/rooms");

        cut.WaitForAssertion(() =>
            cut.Find(".admin-burger").GetAttribute("aria-expanded").ShouldBe("false"));
        cut.Find("#admin-menu").ClassList.ShouldNotContain("is-open");
    }
}
