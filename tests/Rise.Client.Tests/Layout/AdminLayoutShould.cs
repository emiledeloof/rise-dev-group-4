using Microsoft.AspNetCore.Components;
using Radzen;
using Rise.Client.Common;
using Shouldly;

namespace Rise.Client.Layout;

public class AdminLayoutShould : BunitContext
{
    public AdminLayoutShould()
    {
        // the layout hosts the radzen dialogs
        Services.AddRadzenComponents();
        // and the toast host of the admin pages
        Services.AddSingleton(new ToastService());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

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

        cut.FindAll(".admin-nav-title").Select(x => x.TextContent.Trim()).ShouldBe(["Reservations", "Accommodation", "Pricing", "Emails", "Website", "Settings"]);
    }

    [Fact]
    public void LinkToTheContentManagerAndTheReviewsInTheWebsiteGroup()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title").Single(x => x.TextContent.Trim() == "Website").Click();

        cut.FindAll(".admin-sidebar nav a").Select(x => x.GetAttribute("href")).ShouldBe(["/admin/content", "/admin/reviews"]);
    }

    [Fact]
    public void StartWithAllGroupsFolded()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-sidebar nav a").ShouldBeEmpty();
        cut.FindAll(".admin-nav-title").Select(x => x.GetAttribute("aria-expanded")).ShouldBe(["false", "false", "false", "false", "false", "false"]);
    }

    [Fact]
    public void OpenAGroupWhenClickingItsTitle()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").Count.ShouldBe(4);
        cut.FindAll(".admin-nav-title")[0].GetAttribute("aria-expanded").ShouldBe("true");
    }

    [Fact]
    public void FoldAnOpenedGroupAgain()
    {
        var cut = RenderLayout();
        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-nav-title")[0].Click();

        cut.FindAll(".admin-sidebar nav a").ShouldBeEmpty();
    }

    [Fact]
    public void IncludeEmailTemplatesAndContactRequestsUnderEmails()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title")[3].Click();

        cut.FindAll(".admin-sidebar nav a")
            .Select(a => a.GetAttribute("href"))
            .ShouldBe(["/admin/email-templates", "/admin/contact-requests"]);
    }

    [Fact]
    public void IncludeGeneralAndVatRatesUnderSettings()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-nav-title").Single(x => x.TextContent.Trim() == "Settings").Click();

        var settingsLinks = cut.FindAll(".admin-sidebar nav a")
            .Select(a => a.GetAttribute("href"))
            .ToList();

        settingsLinks.ShouldContain("/admin/settings/general");
        settingsLinks.ShouldContain("/admin/settings/vat-rates");
        // the content manager is a part of the website, not a setting
        settingsLinks.ShouldNotContain("/admin/content");
    }

    [Fact]
    public void KeepTheBottomLinksTogetherOutsideTheMenu()
    {
        var cut = RenderLayout();

        cut.FindAll(".admin-sidebar-footer .admin-back").Count.ShouldBe(3);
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
