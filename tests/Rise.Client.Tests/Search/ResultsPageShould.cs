using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Rise.Shared.Rooms;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Search;

/// <summary>
/// tests for the search results page, see Search/Results.razor
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class ResultsPageShould : BunitContext
{
    // dates are relative to today so the tests keep working whatever day they run
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    // fake api, the page gets it instead of the real RoomService
    private readonly FakeRoomService _roomService = new();

    // booking draft the continue btn fills
    private readonly BookingDraft _draft = new();

    /// <summary>
    /// sets up the logger and plugs the fake room service
    /// </summary>
    public ResultsPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);

        // AddSingleton gives this exact object to the page, so the test can read it after
        Services.AddSingleton<IRoomService>(_roomService);
        Services.AddSingleton(_draft);
    }

    // bunit fake NavigationManager, its Uri is the current page
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    // opens the results page with the dates in the url, like after a search
    private IRenderedComponent<Results> RenderWithDates(int checkInInDays, int checkOutInDays)
    {
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(checkInInDays):yyyy-MM-dd}&checkOut={Today.AddDays(checkOutInDays):yyyy-MM-dd}");
        return Render<Results>();
    }

    /// <summary>
    /// one card per room sent by the api
    /// </summary>
    [Fact]
    public void ShowOneCardPerFreeRoom()
    {
        // arrange and act
        var cut = RenderWithDates(2, 5);

        // assert, the fake sends 2 rooms by default
        cut.FindAll(".room-card").Count.ShouldBe(2);
        cut.Markup.ShouldContain("Double Room");
    }

    /// <summary>
    /// the rates sent by the api reach the cards, the double room has 2 and the single room none
    /// </summary>
    [Fact]
    public void PassTheRatesToTheCards()
    {
        // arrange and act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.FindAll(".room-card-rate").Count.ShouldBe(2);
    }

    /// <summary>
    /// the page sends the dates of the url to the api
    /// </summary>
    [Fact]
    public void AskTheApiForTheDatesOfTheUrl()
    {
        // arrange and act
        RenderWithDates(2, 5);

        // assert, Last is the most recent call
        var request = _roomService.Requests.Last();
        request.CheckIn.ShouldBe(Today.AddDays(2));
        request.CheckOut.ShouldBe(Today.AddDays(5));
    }

    /// <summary>
    /// the page sends the adults and rooms count from the url to the api
    /// </summary>
    [Fact]
    public void AskTheApiForAdultsOfTheUrl()
    {
        // arrange and act
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=4&rooms=2");
        Render<Results>();

        // assert
        var request = _roomService.Requests.Last();
        request.Adults.ShouldBe(4);
        request.Rooms.ShouldBe(2);
    }

    /// <summary>
    /// subtitle shows the stay period nights, guest and room count
    /// </summary>
    [Fact]
    public void ShowGuestCountInSubtitle()
    {
        // arrange and act
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=3&rooms=2");
        var cut = Render<Results>();

        // assert
        cut.Find("p.subtitle").TextContent.ShouldContain("3 guests · 2 rooms");
    }

    /// <summary>
    /// no free room shows the message and the btn to change the dates
    /// </summary>
    [Fact]
    public void ShowAMessageWhenNoRoomIsFree()
    {
        // arrange, the api answers with an empty list
        _roomService.Answer = Result.Success(new RoomResponse.Available());

        // act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.FindAll(".room-card").ShouldBeEmpty();
        cut.Markup.ShouldContain("No rooms are available for these dates.");
        cut.Find(".back-btn").TextContent.Trim().ShouldBe("Change dates");
    }

    /// <summary>
    /// a failed api call shows the error msg instead of crashing
    /// </summary>
    [Fact]
    public void ShowAnErrorWhenTheApiFails()
    {
        // arrange, the api answers with an error
        _roomService.Answer = Result<RoomResponse.Available>.Error("server down");

        // act
        var cut = RenderWithDates(2, 5);

        // assert, the msg is an inline alert and no card is shown
        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not load the rooms");
        cut.FindAll(".room-card").ShouldBeEmpty();
    }

    /// <summary>
    /// a stay longer than the max booking length shows the reason the server sends
    /// </summary>
    [Fact]
    public void ShowWhyAStayIsTooLong()
    {
        // arrange, the server refuses the stay
        _roomService.Answer = Result<RoomResponse.Available>.Invalid(
            new ValidationError("Stays are limited to 30 nights. For a longer stay please contact us."));

        // act
        var cut = RenderWithDates(2, 40);

        // assert
        cut.Find(".inline-alert-message").TextContent.ShouldBe("Stays are limited to 30 nights. For a longer stay please contact us.");
        cut.FindAll(".room-card").ShouldBeEmpty();
    }

    /// <summary>
    /// no dates in the url sends the guest back to the search form, without calling the api
    /// </summary>
    [Fact]
    public void GoBackToTheSearchWithoutDates()
    {
        // arrange, url without query string
        Navigation.NavigateTo("search/results");

        // act
        Render<Results>();

        // assert
        Navigation.Uri.ShouldEndWith("/search");
        _roomService.Requests.ShouldBeEmpty();
    }

    /// <summary>
    /// new dates in the url reload the rooms, the trap fixed with OnParametersSetAsync
    /// </summary>
    [Fact]
    public void ReloadTheRoomsWhenTheDatesChange()
    {
        // arrange, first search
        var cut = RenderWithDates(2, 5);

        // act, the search bar sends the guest to the same page with other dates
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(10):yyyy-MM-dd}&checkOut={Today.AddDays(12):yyyy-MM-dd}");

        // assert, WaitForAssertion retries a bit because the page reloads on its own
        cut.WaitForAssertion(() => _roomService.Requests.Last().CheckIn.ShouldBe(Today.AddDays(10)));
    }

    /// <summary>
    /// nothing is picked when the page opens, the summary shows its hint
    /// </summary>
    [Fact]
    public void StartWithAnEmptySelection()
    {
        // arrange and act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.Find(".selection-summary-empty").TextContent.ShouldBe("Choose a rate on a room to add it here.");
    }

    /// <summary>
    /// select on a card adds the room with its cheapest rate to the summary
    /// </summary>
    [Fact]
    public void AddARoomToTheSummaryWithSelect()
    {
        // arrange, the fake double room has 2 rates, the single room none so only 1 select btn
        var cut = RenderWithDates(2, 5);

        // act
        cut.Find(".select-btn").Click();

        // assert, one line with the cheapest rate and the total of the summary
        var line = cut.Find(".selection-summary-room");
        line.QuerySelector(".selection-summary-room-name")!.TextContent.ShouldBe("Double Room");
        line.QuerySelector(".selection-summary-rate-name")!.TextContent.ShouldBe("Non-refundable");
        cut.Find(".selection-summary-total").TextContent.ShouldContain("€327");
    }

    /// <summary>
    /// the excl. VAT amount the server sends with the rate is shown in the summary as info, the total stays incl. VAT
    /// </summary>
    [Fact]
    public void PassTheVatExclusiveTotalOfTheServerToTheSummary()
    {
        // arrange, the server says 327 incl. VAT and 272.50 excl. VAT for the cheapest rate
        _roomService.Answer.Value.Rooms.First().Rates.First().TotalPriceExclVat = 272.50m;
        var cut = RenderWithDates(2, 5);

        // act
        cut.Find(".select-btn").Click();

        // assert
        var line = cut.Find(".selection-summary-room");
        line.QuerySelector(".selection-summary-price")!.TextContent.ShouldBe("€327.00");
        line.QuerySelector(".selection-summary-price-label")!.TextContent.ShouldBe("incl. VAT");
        cut.Find(".selection-summary-total-label").TextContent.ShouldBe("Total (incl. VAT)");
        cut.Find(".selection-summary-total-amount").TextContent.ShouldBe("€327.00");
    }

    /// <summary>
    /// continue keeps the excl. VAT amount of the server in the draft so the overview can show it
    /// </summary>
    [Fact]
    public void KeepTheVatExclusiveTotalOfTheServerInTheDraftOnContinue()
    {
        // arrange, the server says 327 incl. VAT and 272.50 excl. VAT for the cheapest rate
        _roomService.Answer.Value.Rooms.First().Rates.First().TotalPriceExclVat = 272.50m;
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act
        cut.Find(".selection-summary button").Click();

        // assert, the price paid is unchanged
        var room = _draft.Rooms.Single();
        room.TotalPrice.ShouldBe(327m);
        room.TotalPriceExclVat.ShouldBe(272.50m);
        _draft.Total.ShouldBe(327m);
        _draft.IncludesVat.ShouldBeTrue();
    }

    /// <summary>
    /// picking another rate changes the line and the total, the room is not added twice
    /// </summary>
    [Fact]
    public void ChangeTheRateOfARoom()
    {
        // arrange, the room is in the selection with its cheapest rate
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act, pick the fully refundable rate
        cut.FindAll(".room-card-rate-radio")[1].Change(true);

        // assert
        cut.FindAll(".selection-summary-room").Count.ShouldBe(1);
        cut.Find(".selection-summary-rate-name").TextContent.ShouldBe("Fully refundable");
        cut.Find(".selection-summary-total").TextContent.ShouldContain("€417");
    }

    /// <summary>
    /// remove takes the room out of the summary
    /// </summary>
    [Fact]
    public void RemoveARoomFromTheSummary()
    {
        // arrange
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act, the same btn now says remove, Find again because the card was redrawn
        cut.Find(".select-btn").Click();

        // assert
        cut.FindAll(".selection-summary-room").ShouldBeEmpty();
        cut.Find(".selection-summary-empty");
    }

    /// <summary>
    /// new dates empty the selection, the old prices are not valid anymore
    /// </summary>
    [Fact]
    public void EmptyTheSelectionWhenTheDatesChange()
    {
        // arrange, one room picked
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act, the search bar sends the guest to the same page with other dates
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(10):yyyy-MM-dd}&checkOut={Today.AddDays(12):yyyy-MM-dd}");

        // assert, retried a bit because the page reloads on its own
        cut.WaitForAssertion(() => cut.FindAll(".selection-summary-room").ShouldBeEmpty());
    }

    /// <summary>
    /// continue stores the stay and the picked room with its rate in the draft, then goes to the guest details
    /// </summary>
    [Fact]
    public void StoreTheSelectionInTheDraftOnContinue()
    {
        // arrange, the double room with its fully refundable rate
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();
        cut.FindAll(".room-card-rate-radio")[1].Change(true);

        // act
        cut.Find(".selection-summary button").Click();

        // assert
        _draft.CheckIn.ShouldBe(Today.AddDays(2));
        _draft.CheckOut.ShouldBe(Today.AddDays(5));
        var room = _draft.Rooms.Single();
        room.RoomId.ShouldBe(1);
        room.RateId.ShouldBe(2);
        room.TotalPrice.ShouldBe(417m);
        // no VAT in the fake answer, so no excl. VAT amount
        room.TotalPriceExclVat.ShouldBeNull();
        // * the policy text is kept for the overview
        room.CancellationText.ShouldBe("Free cancellation up to 30 days before arrival, 50% refund up to 7 days before");
        Navigation.Uri.ShouldEndWith("/booking/extras");
    }

    /// <summary>
    /// back from the next steps with the same dates, the rooms picked before are selected again
    /// </summary>
    [Fact]
    public void RestoreTheSelectionOfTheDraftForTheSameDates()
    {
        // arrange
        _draft.SetRooms(Today.AddDays(2), Today.AddDays(5), 2,
            [new DraftRoom(1, "Double Room", 2, "Fully refundable", null, 139m, 417m, "Free cancellation up to 30 days before arrival, 50% refund up to 7 days before")]);

        // act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.Find(".selection-summary-rate-name").TextContent.ShouldBe("Fully refundable");
    }

    /// <summary>
    /// a rate of the draft that now needs a longer stay is not restored
    /// </summary>
    [Fact]
    public void NotRestoreARateOfTheDraftThatNeedsALongerStay()
    {
        // arrange, the fake sends the fully refundable rate with a min of 5 nights, the stay is 3
        _roomService.Answer.Value.Rooms.First().Rates.Single(r => r.Id == 2).MinNights = 5;
        _draft.SetRooms(Today.AddDays(2), Today.AddDays(5), 2,
            [new DraftRoom(1, "Double Room", 2, "Fully refundable", null, 139m, 417m, "Free cancellation up to 30 days before arrival, 50% refund up to 7 days before")]);

        // act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.Find(".selection-summary-empty");
    }

    /// <summary>
    /// other dates mean other prices, the draft selection is not restored
    /// </summary>
    [Fact]
    public void NotRestoreTheSelectionOfTheDraftForOtherDates()
    {
        // arrange
        _draft.SetRooms(Today.AddDays(10), Today.AddDays(12), 2,
            [new DraftRoom(1, "Double Room", 2, "Fully refundable", null, 139m, 278m, "Free cancellation up to 30 days before arrival, 50% refund up to 7 days before")]);

        // act
        var cut = RenderWithDates(2, 5);

        // assert
        cut.Find(".selection-summary-empty");
    }

    /// <summary>
    /// recommendation card is displayed when available rooms fit the requested combination
    /// </summary>
    [Fact]
    public void ShowRecommendationCardForMatchingCriteria()
    {
        // arrange & act
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=2&rooms=1");
        var cut = Render<Results>();

        // assert
        cut.Find(".recommendation-card").ShouldNotBeNull();
        cut.Find(".recommendation-title").TextContent.ShouldContain("1 room for 2 guests");
        cut.Find(".recommendation-chip").TextContent.ShouldContain("Double Room");
    }

    /// <summary>
    /// clicking select combination button populates the selection with the recommended rooms
    /// </summary>
    [Fact]
    public void ApplyRecommendationWhenButtonClick()
    {
        // arrange
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=2&rooms=1");
        var cut = Render<Results>();

        // act
        cut.Find(".recommendation-btn").Click();

        // assert
        cut.FindAll(".selection-summary-room").Count.ShouldBe(1);
        cut.Find(".selection-summary-room-name").TextContent.ShouldBe("Double Room");
        cut.Find(".recommendation-applied").TextContent.ShouldContain("Selected");
    }

    /// <summary>
    /// recommended combination can be selected for multiple rooms
    /// </summary>
    [Fact]
    public void ApplyMultiRoomRecommendationWhenMultipleRoomsAvailable()
    {
        // arrange: 2 rooms with rates
        _roomService.Answer = Result.Success(new RoomResponse.Available
        {
            Rooms =
            [
                new RoomDto.Available
                {
                    RoomTypeId = 1, RoomIds = [1], Name = "Double Room", MaxGuests = 2, PricePerNight = 100m, Nights = 3, TotalPrice = 300m,
                    Rates = [new RateDto.Available { Id = 10, Name = "Standard", PricePerNight = 100m, TotalPrice = 300m, IsRefundable = false, FullRefundDays = 0, PartialRefundDays = 0, PartialRefundPercent = 0 }]
                },
                new RoomDto.Available
                {
                    RoomTypeId = 2, RoomIds = [2], Name = "Deluxe Room", MaxGuests = 2, PricePerNight = 150m, Nights = 3, TotalPrice = 450m,
                    Rates = [new RateDto.Available { Id = 20, Name = "Standard", PricePerNight = 150m, TotalPrice = 450m, IsRefundable = false, FullRefundDays = 0, PartialRefundDays = 0, PartialRefundPercent = 0 }]
                }
            ]
        });

        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=3&rooms=2");
        var cut = Render<Results>();

        // act
        cut.Find(".recommendation-btn").Click();

        // assert: both rooms selected, total is 300 + 450 = 750
        cut.FindAll(".selection-summary-room").Count.ShouldBe(2);
        cut.Find(".selection-summary-total").TextContent.ShouldContain("€750");
    }

    /// <summary>
    /// recommendation card is not displayed when not enough rooms are available for the target room count
    /// </summary>
    [Fact]
    public void NotShowRecommendationCardWhenNotEnoughRoomsAvailable()
    {
        // arrange: only 1 room with rates is available in the fake service, but guest requests 2 rooms
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=2&rooms=2");
        var cut = Render<Results>();

        // assert: only 1 room available with rates, so cannot satisfy 2 rooms
        cut.FindAll(".recommendation-card").ShouldBeEmpty();
    }

    /// <summary>
    /// some rooms are free but they can't fit the group, the page still suggests the dates that fit
    /// </summary>
    [Fact]
    public void SuggestOtherDatesWhenTheFreeRoomsCantFitTheGroup()
    {
        // arrange, the fake keeps its 2 free rooms and adds a period that fits
        _roomService.Answer.Value.AlternativePeriods =
        [
            new RoomResponse.AlternativeStayPeriodDto { CheckIn = Today.AddDays(10), CheckOut = Today.AddDays(13), Nights = 3, PriceFrom = 600m },
        ];

        // act
        var cut = RenderWithDates(2, 5);

        // assert, the rooms and the suggestion are both shown
        cut.FindAll(".room-card").Count.ShouldBe(2);
        cut.Find(".not-enough-rooms").ShouldNotBeNull();
        cut.FindAll(".alternative-period-card").Count.ShouldBe(1);
    }

    // the double type of the fake gets 2 free rooms, 1 and 3
    private void GiveTheDoubleTypeTwoRooms()
        => _roomService.Answer.Value.Rooms.First().RoomIds = [1, 3];

    /// <summary>
    /// the card tells how many rooms of the type are still free
    /// </summary>
    [Fact]
    public void ShowHowManyRoomsOfATypeAreFree()
    {
        // arrange
        GiveTheDoubleTypeTwoRooms();

        // act
        var cut = RenderWithDates(2, 5);

        // assert, the double type has 2 rooms, the single type 1
        var available = cut.FindAll(".room-card-available").Select(p => p.TextContent).ToList();
        available.ShouldBe(["2 rooms available", "1 room available"]);
    }

    /// <summary>
    /// the + adds a second room of the type, the summary shows one line per room
    /// </summary>
    [Fact]
    public void AddASecondRoomOfTheSameType()
    {
        // arrange
        GiveTheDoubleTypeTwoRooms();
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act
        cut.Find("[aria-label='Add a room']").Click();

        // assert, 2 lines and the + is disabled, the type has no 3rd free room
        cut.Find(".room-card-count-value").TextContent.ShouldBe("2");
        cut.FindAll(".selection-summary-room").Count.ShouldBe(2);
        cut.Find("[aria-label='Add a room']").HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>
    /// the - on the last room of a type takes the type out of the selection
    /// </summary>
    [Fact]
    public void RemoveTheTypeWhenTheLastRoomIsTakenOff()
    {
        // arrange
        GiveTheDoubleTypeTwoRooms();
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();

        // act
        cut.Find("[aria-label='Remove a room']").Click();

        // assert
        cut.FindAll(".selection-summary-room").ShouldBeEmpty();
    }

    /// <summary>
    /// the booking needs physical rooms, continue puts the free rooms of the type in the draft
    /// </summary>
    [Fact]
    public void PutTheFreeRoomsOfTheTypeInTheDraftOnContinue()
    {
        // arrange
        GiveTheDoubleTypeTwoRooms();
        var cut = RenderWithDates(2, 5);
        cut.Find(".select-btn").Click();
        cut.Find("[aria-label='Add a room']").Click();

        // act
        cut.Find(".selection-summary button").Click();

        // assert, rooms 1 and 3 with the rate of the type
        _draft.Rooms.Select(r => r.RoomId).ShouldBe([1, 3]);
        _draft.Rooms.ShouldAllBe(r => r.RoomName == "Double Room" && r.RateId == 1);
    }

    /// <summary>
    /// a type with one free room has no + and -, only remove
    /// </summary>
    [Fact]
    public void NotShowTheCountForATypeWithOneFreeRoom()
    {
        // arrange
        var cut = RenderWithDates(2, 5);

        // act
        cut.Find(".select-btn").Click();

        // assert
        cut.FindAll(".room-card-count").ShouldBeEmpty();
    }

    /// <summary>
    /// 3 adults with 1 double room can't continue, a 2nd room makes it possible
    /// </summary>
    [Fact]
    public void AskForAnOtherRoomWhenThePickedRoomsAreTooSmall()
    {
        // arrange, 2 free double rooms and a group of 3
        GiveTheDoubleTypeTwoRooms();
        Navigation.NavigateTo($"search/results?checkIn={Today.AddDays(2):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&adults=3&rooms=2");
        var cut = Render<Results>();

        // act, only 1 double room picked
        while (cut.FindAll(".selection-summary-room").Count > 0)
            cut.Find("[aria-label='Remove a room']").Click();
        cut.Find(".select-btn").Click();

        // assert, warning, disabled btn and nothing in the draft even if continue is forced
        cut.Find(".selection-summary-warning").TextContent.ShouldContain("fit 2 guests, you are 3");
        cut.Find(".selection-summary button").HasAttribute("disabled").ShouldBeTrue();
        cut.Find(".selection-summary button").Click();
        _draft.HasRooms.ShouldBeFalse();
        Navigation.Uri.ShouldContain("/search/results");

        // act, a 2nd double room
        cut.Find("[aria-label='Add a room']").Click();

        // assert, 4 beds for 3 guests, continue works
        cut.FindAll(".selection-summary-warning").ShouldBeEmpty();
        cut.Find(".selection-summary button").Click();
        _draft.Rooms.Count.ShouldBe(2);
        Navigation.Uri.ShouldEndWith("/booking/extras");
    }
}
