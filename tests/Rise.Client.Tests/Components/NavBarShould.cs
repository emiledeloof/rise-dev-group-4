using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Shouldly;

namespace Rise.Client.Components;

/// <summary>
/// tests for the burger menu of the guest navbar, only shown on small screens by bulma
/// </summary>
public class NavBarShould : BunitContext
{
    /// <summary>
    /// the language selector talks to the real i18n lib, a stub keeps these tests about the menu only
    /// </summary>
    public NavBarShould()
    {
        ComponentFactories.AddStub<LanguageSelector>();
    }

    [Fact]
    public void StartWithTheMenuClosed()
    {
        var cut = Render<NavBar>();

        var burger = cut.Find(".navbar-burger");
        burger.GetAttribute("aria-expanded").ShouldBe("false");
        burger.GetAttribute("aria-label").ShouldBe("Open the menu");
        cut.Find("#site-menu").ClassList.ShouldNotContain("is-active");
    }

    [Fact]
    public void PointTheBurgerToTheMenuItOpens()
    {
        var cut = Render<NavBar>();

        cut.Find(".navbar-burger").GetAttribute("aria-controls").ShouldBe("site-menu");
    }

    [Fact]
    public void OpenTheMenuWhenClickingTheBurger()
    {
        var cut = Render<NavBar>();

        cut.Find(".navbar-burger").Click();

        var burger = cut.Find(".navbar-burger");
        burger.GetAttribute("aria-expanded").ShouldBe("true");
        burger.GetAttribute("aria-label").ShouldBe("Close the menu");
        burger.ClassList.ShouldContain("is-active");
        cut.Find("#site-menu").ClassList.ShouldContain("is-active");
    }

    [Fact]
    public void CloseTheMenuWhenClickingTheBurgerAgain()
    {
        var cut = Render<NavBar>();
        cut.Find(".navbar-burger").Click();

        cut.Find(".navbar-burger").Click();

        cut.Find(".navbar-burger").GetAttribute("aria-expanded").ShouldBe("false");
        cut.Find("#site-menu").ClassList.ShouldNotContain("is-active");
    }

    [Fact]
    public void CloseTheMenuAfterNavigating()
    {
        var cut = Render<NavBar>();
        cut.Find(".navbar-burger").Click();

        // ? bunit does not follow a click on a link, navigating by code fires the same event
        Services.GetRequiredService<NavigationManager>().NavigateTo("rooms");

        cut.WaitForAssertion(() =>
            cut.Find(".navbar-burger").GetAttribute("aria-expanded").ShouldBe("false"));
        cut.Find("#site-menu").ClassList.ShouldNotContain("is-active");
    }

    [Fact]
    public void CloseTheMenuWithTheEscapeKey()
    {
        var cut = Render<NavBar>();
        cut.Find(".navbar-burger").Click();

        cut.Find(".navbar-burger").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        cut.Find(".navbar-burger").GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public void EndActiveSimulationWhenClickingBookARoom()
    {
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        Services.AddSingleton(draft);
        var cut = Render<NavBar>();

        cut.Find("a[href='search']").Click();

        draft.IsSimulation.ShouldBeFalse();
        draft.HasRooms.ShouldBeFalse();
    }

    [Fact]
    public void KeepManualBookingIntactWhenClickingBookARoom()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        Services.AddSingleton(draft);
        var cut = Render<NavBar>();

        cut.Find("a[href='search']").Click();

        draft.IsManualBooking.ShouldBeTrue();
        draft.Source.ShouldBe("Phone");
    }
}
