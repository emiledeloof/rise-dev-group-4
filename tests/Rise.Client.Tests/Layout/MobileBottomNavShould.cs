using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Shouldly;

namespace Rise.Client.Layout;

/// <summary>
/// bUnit tests for <see cref="MobileBottomNav"/>.
/// </summary>
public class MobileBottomNavShould : BunitContext
{
    [Fact]
    public void RenderAccessibleBottomNavigationMatchingTopMenuRoutes()
    {
        var cut = Render<MobileBottomNav>();

        var nav = cut.Find("nav.mobile-bottom-nav");
        nav.GetAttribute("aria-label").ShouldBe("Mobile navigation");

        cut.FindAll("nav.mobile-bottom-nav a")
            .Select(a => a.GetAttribute("href"))
            .ShouldBe(["rooms", "estate", "search", "reviews", "contact"]);
    }

    [Fact]
    public void HighlightActiveRouteOnNavigation()
    {
        var cut = Render<MobileBottomNav>();
        var navigation = Services.GetRequiredService<NavigationManager>();

        navigation.NavigateTo("rooms");
        cut.WaitForAssertion(() =>
            cut.Find("a[href='rooms']").ClassList.ShouldContain("active"));

        navigation.NavigateTo("reviews");
        cut.WaitForAssertion(() =>
        {
            cut.Find("a[href='reviews']").ClassList.ShouldContain("active");
            cut.Find("a[href='rooms']").ClassList.ShouldNotContain("active");
        });

        navigation.NavigateTo("contact");
        cut.WaitForAssertion(() =>
            cut.Find("a[href='contact']").ClassList.ShouldContain("active"));
    }

    [Fact]
    public void EndActiveSimulationWhenClickingBookLink()
    {
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        Services.AddSingleton(draft);
        var cut = Render<MobileBottomNav>();

        cut.Find("a[href='search']").Click();

        draft.IsSimulation.ShouldBeFalse();
        draft.HasRooms.ShouldBeFalse();
    }

    [Fact]
    public void KeepManualBookingWhenClickingBookLink()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        Services.AddSingleton(draft);
        var cut = Render<MobileBottomNav>();

        cut.Find("a[href='search']").Click();

        draft.IsManualBooking.ShouldBeTrue();
        draft.Source.ShouldBe("Phone");
    }
}
