using Microsoft.AspNetCore.Components;
using Rise.Client.Tests.ExtraServices;
using Rise.Shared.ExtraServices;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for the extras step of the booking, see Bookings/Extras.razor
/// the fake offers an active breakfast of 15 per person per night and an inactive cleaning,
/// the test draft is 3 nights for 2 guests in a room of 327
/// </summary>
public class ExtrasShould : BunitContext
{
    private readonly FakeExtraServiceService _extraServices = new();

    public ExtrasShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IExtraServiceService>(_extraServices);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<Extras> RenderWith(BookingDraft draft)
    {
        Services.AddSingleton(draft);
        Navigation.NavigateTo("booking/extras");
        return Render<Extras>();
    }

    private static void ClickPlus(IRenderedComponent<Extras> cut, int times = 1)
    {
        for (var i = 0; i < times; i++)
            cut.FindAll(".extra-step-btn")[1].Click();
    }

    [Fact]
    public void ExplainThatExtrasNeedARoom()
    {
        // arrange and act, eg after a page refresh
        var cut = RenderWith(new BookingDraft());

        // assert
        cut.Find(".extras-notice").TextContent.ShouldContain("Extras can only be added together with a room");
        cut.FindAll(".extra-card").ShouldBeEmpty();
    }

    [Fact]
    public void ShowOnlyTheActiveExtras()
    {
        // arrange and act
        var cut = RenderWith(TestDrafts.WithRooms());

        // assert
        var card = cut.Find(".extra-card");
        cut.FindAll(".extra-card").Count.ShouldBe(1);
        card.TextContent.ShouldContain("Breakfast");
        card.TextContent.ShouldContain("€15.00 per person, per night");
        card.TextContent.ShouldContain("Nights (max 3) · 2 guests");
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void SayThePricesIncludeVatOnlyWhenVatApplies(bool withVat, int expected)
    {
        // arrange, the room prices of the draft tell whether VAT is on
        var cut = RenderWith(TestDrafts.WithRooms(withVat: withVat));

        // act, a picked extra also shows the label under its total
        cut.FindAll(".extra-step-btn")[1].Click();

        // assert, on the price line and under the total
        cut.Find(".extra-card").TextContent.Split("incl. VAT").Length.ShouldBe(expected + 1);
    }

    /// <summary>
    /// client decision 15/10: no breakfast on the arrival day, the guest sees it starts the day after
    /// </summary>
    [Fact]
    public void StartPerNightExtrasTheDayAfterArrival()
    {
        var cut = RenderWith(TestDrafts.WithRooms());

        cut.Find(".extra-card").TextContent.ShouldContain(
            $"From {TestDrafts.CheckIn.AddDays(1):ddd d MMM}, not on the arrival day");
    }

    [Fact]
    public void ShowAnEmptyStateWhenNoExtraIsActive()
    {
        // arrange
        _extraServices.Services = [];

        // act
        var cut = RenderWith(TestDrafts.WithRooms());

        // assert, no made up extras and the guest can still continue
        cut.Find(".extras-empty").TextContent.ShouldContain("no extras available");
        cut.FindAll(".extra-card").ShouldBeEmpty();
        cut.Find(".extras-summary button").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void ShowAnErrorWhenTheExtrasCantBeLoaded()
    {
        _extraServices.FailAvailable = true;

        var cut = RenderWith(TestDrafts.WithRooms());

        cut.Find(".extras-empty").TextContent.ShouldContain("could not load the extras");
    }

    [Fact]
    public void NotGoAboveTheNightsOfTheStay()
    {
        // arrange
        var cut = RenderWith(TestDrafts.WithRooms());

        // act
        ClickPlus(cut, 3);

        // assert
        cut.Find(".extra-quantity").TextContent.ShouldBe("3");
        cut.FindAll(".extra-step-btn")[1].HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void StoreThePickedExtrasAndGoToTheGuestDetails()
    {
        // arrange
        var draft = TestDrafts.WithRooms();
        var cut = RenderWith(draft);
        ClickPlus(cut, 2);

        // act
        cut.Find(".extras-summary button").Click();

        // assert, 15 x 2 days x 2 guests
        var extra = draft.Extras.ShouldHaveSingleItem();
        extra.ExtraServiceId.ShouldBe(1);
        extra.Quantity.ShouldBe(2);
        extra.TotalPrice.ShouldBe(60m);
        extra.Label.ShouldBe("Breakfast × 2 nights");
        draft.Total.ShouldBe(387m);
        draft.SetGuest(TestDrafts.Guest);
        draft.ToCreateRequest().Extras.ShouldHaveSingleItem().Quantity.ShouldBe(2);
        Navigation.Uri.ShouldEndWith("/guests/create");
    }

    [Fact]
    public void ShowTheExtrasPickedBefore()
    {
        // arrange, back from the guest form
        var draft = TestDrafts.WithRooms();
        draft.SetExtras([new DraftExtra(1, "Breakfast × 2 nights", 2, 60m)]);

        // act
        var cut = RenderWith(draft);

        // assert
        cut.Find(".extra-quantity").TextContent.ShouldBe("2");
        cut.Find(".extras-summary").TextContent.ShouldContain("Breakfast × 2 nights");
    }

    [Fact]
    public void HideAnExtraAlreadyIncludedInTheRate()
    {
        // arrange, the rate of the room already includes the breakfast of the fake
        var draft = new BookingDraft();
        var room = TestDrafts.DoubleRoom with { IncludedServiceIds = [1] };
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [room]);

        // act
        var cut = RenderWith(draft);

        // assert
        cut.FindAll(".extra-card").ShouldBeEmpty();
    }

    [Fact]
    public void SkipGuestDetailsAndGoDirectlyToOverviewInSimulationMode()
    {
        // arrange
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        var cut = RenderWith(draft);
        ClickPlus(cut, 2);

        // act
        cut.Find(".extras-summary button").Click();

        // assert
        cut.Find(".simulation-banner").TextContent.ShouldContain("Simulation mode");
        draft.Extras.ShouldHaveSingleItem().TotalPrice.ShouldBe(60m);
        draft.Total.ShouldBe(387m);
        Navigation.Uri.ShouldEndWith("/booking/overview");
    }

    /// <summary>
    /// the guest can go back to the rooms of the same stay to pick an other room or rate
    /// </summary>
    [Fact]
    public void LinkBackToTheAvailableRoomsOfTheSameStay()
    {
        // act
        var cut = RenderWith(TestDrafts.WithRooms());

        // assert
        var back = cut.Find(".extras-back-btn");
        back.TextContent.Trim().ShouldBe("Back to available rooms");
        back.GetAttribute("href").ShouldBe($"/search/results?checkIn={TestDrafts.CheckIn:yyyy-MM-dd}&checkOut={TestDrafts.CheckOut:yyyy-MM-dd}&adults={TestDrafts.Adults}&rooms=1");
    }
}
