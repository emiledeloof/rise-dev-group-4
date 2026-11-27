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

    // ──────────────────────────────────────────────
    // GDPR erasure
    // ──────────────────────────────────────────────

    // bob's row, his stays are over, ann stays now
    private static AngleSharp.Dom.IElement EraseButtonOf(IRenderedComponent<GuestList> cut, string name)
        => cut.FindAll("li.guest-row").Single(x => x.TextContent.Contains(name)).QuerySelector(".guest-erase")!;

    [Fact]
    public void BlockTheErasureOfAGuestWhoIsStaying()
    {
        var cut = Render<GuestList>();

        var button = EraseButtonOf(cut, "Ann Peeters");
        button.HasAttribute("disabled").ShouldBeTrue();
        button.GetAttribute("title").ShouldBe("This guest has a stay now or later");
    }

    [Fact]
    public void AskBeforeErasingAGuest()
    {
        var cut = Render<GuestList>();

        EraseButtonOf(cut, "Bob Maes").Click();

        cut.Find("#guest-erase-heading").TextContent.ShouldBe("Delete the personal data of Bob Maes?");
        _guestService.ErasedGuestIds.ShouldBeEmpty();
    }

    [Fact]
    public void EraseTheGuestOnceConfirmed()
    {
        var cut = Render<GuestList>();
        EraseButtonOf(cut, "Bob Maes").Click();

        cut.Find(".guest-erase-confirm").Click();

        _guestService.ErasedGuestIds.ShouldBe([2]);
        cut.FindAll(".guest-erase-panel").ShouldBeEmpty();
        cut.Find(".guest-erased").TextContent.ShouldBe("The personal data of Bob Maes is deleted.");
    }

    [Fact]
    public void ReloadTheListAfterTheErasure()
    {
        var cut = Render<GuestList>();
        EraseButtonOf(cut, "Bob Maes").Click();
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index { Guests = [], TotalCount = 0 });

        cut.Find(".guest-erase-confirm").Click();

        cut.FindAll("li.guest-row").ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheGuestWhenCancelled()
    {
        var cut = Render<GuestList>();
        EraseButtonOf(cut, "Bob Maes").Click();

        cut.FindAll(".guest-erase-actions button").Single(x => x.TextContent.Trim() == "Cancel").Click();

        cut.FindAll(".guest-erase-panel").ShouldBeEmpty();
        _guestService.ErasedGuestIds.ShouldBeEmpty();
    }

    [Fact]
    public void ShowWhyTheServerRefused()
    {
        _guestService.DeleteAnswer = Result.Conflict("This guest has a stay now or later, cancel it before erasing the guest.");
        var cut = Render<GuestList>();
        EraseButtonOf(cut, "Bob Maes").Click();

        cut.Find(".guest-erase-confirm").Click();

        cut.Find(".guest-erase-error").TextContent.ShouldBe("This guest has a stay now or later, cancel it before erasing the guest.");
        cut.FindAll(".guest-erase-panel").Count.ShouldBe(1);
    }
}
