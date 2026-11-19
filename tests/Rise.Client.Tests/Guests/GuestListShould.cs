using Ardalis.Result;
using Rise.Client.Pages;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Guests;

/// <summary>
/// tests for the admin guest list, see Pages/GuestList.razor
/// </summary>
public class GuestListShould : BunitContext
{
    private readonly FakeGuestService _guestService = new();

    public GuestListShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IGuestService>(_guestService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
    }

    [Fact]
    public void ShowTheNameEmailAndPhoneOfEachGuest()
    {
        var cut = Render<GuestList>();

        var rows = cut.FindAll("li.guest-row");
        rows.Count.ShouldBe(2);
        rows[0].QuerySelector(".guest-name")!.TextContent.ShouldContain("Ann Peeters");
        rows[0].QuerySelector(".guest-email")!.TextContent.ShouldBe("ann@example.com");
        rows[0].QuerySelector(".guest-phone")!.TextContent.ShouldBe("+32 470 12 34 56");
    }

    [Fact]
    public void LinkTheEmailAndPhoneSoTheAdminCanContactTheGuest()
    {
        var cut = Render<GuestList>();

        cut.Find(".guest-email").GetAttribute("href").ShouldBe("mailto:ann@example.com");
        cut.Find(".guest-phone").GetAttribute("href").ShouldBe("tel:+32 470 12 34 56");
    }

    [Fact]
    public void TagTheGuestStayingNow()
    {
        var cut = Render<GuestList>();

        cut.FindAll(".guest-staying").ShouldHaveSingleItem();
        cut.FindAll("li.guest-row")[0].QuerySelector(".guest-staying").ShouldNotBeNull();
    }

    [Fact]
    public void ShowTheNumberOfBookingsAndTheLastStay()
    {
        var cut = Render<GuestList>();

        var bob = cut.FindAll("li.guest-row")[1];
        bob.QuerySelector(".guest-booking-count")!.TextContent.ShouldBe("2 bookings");
        bob.QuerySelector(".guest-last-stay")!.TextContent.ShouldStartWith("Last stay");
    }

    [Fact]
    public void CallTheStayOfTheGuestStayingNowTheCurrentStay()
    {
        var cut = Render<GuestList>();

        cut.FindAll("li.guest-row")[0].QuerySelector(".guest-last-stay")!.TextContent.ShouldStartWith("Current stay");
    }

    [Fact]
    public void CallABookingStillAheadAnUpcomingStay()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index
        {
            Guests =
            [
                new GuestDto.Index
                {
                    Id = 3, Name = "Cara Janssens", Email = "cara@example.com", Phone = "+32 470 00 00 00",
                    BookingCount = 1, LastCheckIn = today.AddDays(30), LastCheckOut = today.AddDays(33),
                },
            ],
            TotalCount = 1,
        });

        var cut = Render<GuestList>();

        cut.Find(".guest-last-stay").TextContent.ShouldStartWith("Upcoming stay");
    }

    [Fact]
    public void SendTheSearchAndStartAgainOnTheFirstPage()
    {
        var cut = Render<GuestList>();

        cut.Find("#guest-search").Change("bob");
        cut.Find("form.guest-search").Submit();

        _guestService.LastRequest!.SearchTerm.ShouldBe("bob");
        _guestService.LastRequest.Skip.ShouldBe(0);
        cut.Find(".guest-list-title").TextContent.ShouldBe("Guests matching \"bob\"");
    }

    [Fact]
    public void SayWhenNoGuestMatchesTheSearch()
    {
        var cut = Render<GuestList>();
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index { Guests = [], TotalCount = 0 });

        cut.Find("#guest-search").Change("nobody");
        cut.Find("form.guest-search").Submit();

        cut.Find(".guest-empty").TextContent.ShouldBe("No guest matches this search.");
    }

    [Fact]
    public void ShowAnErrorWhenTheGuestsCannotBeLoaded()
    {
        _guestService.IndexAnswer = Result.Error("boom");

        var cut = Render<GuestList>();

        cut.Find(".notification.is-danger").TextContent.ShouldBe("The guests could not be loaded.");
    }

    [Fact]
    public void AskTheNextPage()
    {
        _guestService.IndexAnswer.Value.TotalCount.ShouldBe(2);
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index
        {
            Guests = _guestService.IndexAnswer.Value.Guests,
            TotalCount = 25,
        });
        var cut = Render<GuestList>();

        cut.Find(".pagination-next").Click();

        _guestService.LastRequest!.Skip.ShouldBe(10);
        _guestService.LastRequest.Take.ShouldBe(10);
    }
}
