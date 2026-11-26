using Microsoft.AspNetCore.Components;
using Rise.Client.Components;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// Tests for automatic ending of simulation mode when leaving the booking flow.
/// </summary>
public class SimulationFlowTrackerShould : BunitContext
{
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Theory]
    [InlineData("search", true)]
    [InlineData("/search", true)]
    [InlineData("search/results?checkIn=2026-10-01&checkOut=2026-10-04&adults=2", true)]
    [InlineData("rooms/3?checkIn=2026-10-01&checkOut=2026-10-04&adults=2", true)]
    [InlineData("booking/extras", true)]
    [InlineData("booking/overview", true)]
    [InlineData("", false)]
    [InlineData("/", false)]
    [InlineData("rooms", false)]
    [InlineData("estate", false)]
    [InlineData("reviews", false)]
    [InlineData("contact", false)]
    [InlineData("guests/create", false)]
    [InlineData("admin/booking-list", false)]
    [InlineData("booking/details/abc", false)]
    public void ClassifySimulationFlowRoutesCorrectly(string relativePath, bool expected)
    {
        BookingDraft.IsSimulationRoute(relativePath).ShouldBe(expected);
    }

    [Fact]
    public void KeepSimulationActiveWhileNavigatingWithinBookingFlow()
    {
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        Services.AddSingleton(draft);
        Render<SimulationFlowTracker>();

        Navigation.NavigateTo("/search");
        Navigation.NavigateTo("/search/results?checkIn=2026-10-01&checkOut=2026-10-04&adults=2");
        Navigation.NavigateTo("/rooms/1?checkIn=2026-10-01&checkOut=2026-10-04&adults=2");
        Navigation.NavigateTo("/booking/extras");
        Navigation.NavigateTo("/booking/overview");

        draft.IsSimulation.ShouldBeTrue();
        draft.HasRooms.ShouldBeTrue();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/rooms")]
    [InlineData("/admin/booking-list")]
    [InlineData("/guests/create")]
    public void EndSimulationAndClearDraftWhenLeavingBookingFlow(string destination)
    {
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        Services.AddSingleton(draft);
        Render<SimulationFlowTracker>();

        Navigation.NavigateTo(destination);

        draft.IsSimulation.ShouldBeFalse();
        draft.HasRooms.ShouldBeFalse();
    }

    [Fact]
    public void NotClearManualBookingWhenEndSimulationIsCalled()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);

        draft.EndSimulation();

        draft.IsManualBooking.ShouldBeTrue();
        draft.Source.ShouldBe("Phone");
        draft.HasRooms.ShouldBeTrue();
    }

    [Fact]
    public void HideSimulationBannerImmediatelyWhenSimulationEnds()
    {
        var draft = new BookingDraft();
        draft.StartSimulation();
        Services.AddSingleton(draft);
        var cut = Render<SimulationBanner>();

        cut.FindAll(".simulation-banner").Count.ShouldBe(1);

        draft.EndSimulation();

        cut.WaitForAssertion(() => cut.FindAll(".simulation-banner").ShouldBeEmpty());
    }
}
