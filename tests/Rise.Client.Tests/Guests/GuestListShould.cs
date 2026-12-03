using Ardalis.Result;
using Rise.Client.Bookings;
using Rise.Client.Common;
using Rise.Client.Pages;
using Rise.Shared.Bookings;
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
    private readonly FakeBookingAdminService _bookingService = new();
    private readonly ToastService _toasts = new();

    public GuestListShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IGuestService>(_guestService);
        Services.AddSingleton<IBookingAdminService>(_bookingService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
    }

    [Fact]
    public void ShowTheNameEmailAndPhoneOfEachGuest()
    {
        var cut = Render<GuestList>();

        var rows = cut.FindAll("tr.guest-row");
        rows.Count.ShouldBe(2);
        rows[0].QuerySelector(".guest-name")!.TextContent.ShouldContain("Ann Peeters");
        rows[0].QuerySelector(".guest-email")!.TextContent.ShouldBe("ann@example.com");
        rows[0].QuerySelector(".guest-phone")!.TextContent.ShouldBe("+32 470 12 34 56");
    }

    [Fact]
    public void SaveThePayOnSiteSwitchOfAGuest()
    {
        var cut = Render<GuestList>();

        cut.FindAll(".guest-on-site input")[1].Change(true);

        var request = _guestService.OnSitePaymentRequests.ShouldHaveSingleItem();
        request.GuestId.ShouldBe(2);
        request.CanPayOnSite.ShouldBeTrue();
        cut.FindAll(".guest-on-site input")[1].HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void KeepTheSwitchOffWhenSavingFails()
    {
        _guestService.OnSitePaymentAnswer = Result.Error();
        var cut = Render<GuestList>();

        cut.FindAll(".guest-on-site input")[1].Change(true);

        cut.FindAll(".guest-on-site input")[1].HasAttribute("checked").ShouldBeFalse();
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("Bob Maes");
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
        cut.FindAll("tr.guest-row")[0].QuerySelector(".guest-staying").ShouldNotBeNull();
    }

    [Fact]
    public void ShowTheNumberOfBookingsAndTheLastStay()
    {
        var cut = Render<GuestList>();

        var bob = cut.FindAll("tr.guest-row")[1];
        bob.QuerySelector(".guest-stay-count")!.TextContent.ShouldBe("2");
        bob.QuerySelector(".guest-last-stay")!.TextContent.Trim().ShouldStartWith("Last stay");
    }

    [Fact]
    public void CallTheStayOfTheGuestStayingNowTheCurrentStay()
    {
        var cut = Render<GuestList>();

        cut.FindAll("tr.guest-row")[0].QuerySelector(".guest-last-stay")!.TextContent.Trim().ShouldStartWith("Current stay");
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
                    StayCount = 1, LastCheckIn = today.AddDays(30), LastCheckOut = today.AddDays(33),
                },
            ],
            TotalCount = 1,
        });

        var cut = Render<GuestList>();

        cut.Find(".guest-last-stay").TextContent.Trim().ShouldStartWith("Upcoming stay");
    }

    [Fact]
    public void SendTheSearchAndStartAgainOnTheFirstPage()
    {
        var cut = Render<GuestList>();

        cut.Find("#guest-search").Change("bob");
        cut.Find("form.guest-search").Submit();

        _guestService.LastRequest!.SearchTerm.ShouldBe("bob");
        _guestService.LastRequest.Skip.ShouldBe(0);
    }

    [Fact]
    public void LinkThePrintAndExportButtonsToTheFilesOfTheSearch()
    {
        var cut = Render<GuestList>();

        cut.Find("#guest-search").Change("bob & co");
        cut.Find("form.guest-search").Submit();

        cut.Find(".guest-print").GetAttribute("href").ShouldBe("/api/guests/pdf?searchTerm=bob%20%26%20co");
        var export = cut.Find(".guest-export");
        export.GetAttribute("href").ShouldBe("/api/guests/excel?searchTerm=bob%20%26%20co");
        export.HasAttribute("download").ShouldBeTrue();
    }

    [Theory]
    [InlineData(".guest-print")]
    [InlineData(".guest-export")]
    public void DisableTheFileButtonsWhenThereIsNoGuest(string button)
    {
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index { Guests = [], TotalCount = 0 });

        var cut = Render<GuestList>();

        var link = cut.Find(button);
        link.HasAttribute("href").ShouldBeFalse();
        link.GetAttribute("aria-disabled").ShouldBe("true");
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

        cut.Find(".inline-alert-message").TextContent.ShouldBe("The guests could not be loaded.");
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
    // ── booking history popup ──────────────────────────────────────────────────

    [Fact]
    public void AskTheBookingsOfTheClickedGuestNewestFirst()
    {
        var cut = Render<GuestList>();

        cut.FindAll(".guest-open")[1].Click();

        var request = _bookingService.IndexRequests.ShouldHaveSingleItem();
        request.GuestId.ShouldBe(2);
        request.OrderBy.ShouldBe("CheckIn");
        request.OrderDescending.ShouldBeTrue();
        cut.Find("#guest-history-title").TextContent.ShouldBe("Bob Maes");
    }

    [Fact]
    public void ShowEachBookingWithItsStatusAndLinkToItsDetail()
    {
        var cut = Render<GuestList>();

        cut.FindAll(".guest-open")[1].Click();

        var bookings = cut.FindAll("a.guest-history-booking");
        bookings.Count.ShouldBe(3);
        bookings[0].GetAttribute("href").ShouldBe("admin/bookings/1");
        bookings[0].QuerySelector(".guest-history-number")!.TextContent.ShouldBe("20261001-SVM-000001");
        bookings[0].TextContent.ShouldContain("Paid");
    }

    [Fact]
    public void SayWhenTheGuestHasNoBookings()
    {
        _bookingService.IndexAnswer = Result.Success(new BookingResponse.Index { Bookings = [], TotalCount = 0 });
        var cut = Render<GuestList>();

        cut.FindAll(".guest-open")[0].Click();

        cut.Find(".guest-history-state").TextContent.ShouldBe("No bookings yet.");
    }

    [Fact]
    public void ShowAnErrorWhenTheBookingsCannotBeLoaded()
    {
        _bookingService.IndexAnswer = Result.Error("boom");
        var cut = Render<GuestList>();

        cut.FindAll(".guest-open")[0].Click();

        cut.Find(".guest-history .inline-alert-message").TextContent.ShouldBe("The bookings could not be loaded.");
    }

    [Fact]
    public void CloseTheHistory()
    {
        var cut = Render<GuestList>();
        cut.FindAll(".guest-open")[0].Click();

        cut.Find(".guest-history-close").Click();

        cut.FindAll(".guest-history").ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheBookingsOfTheOpenGuestWhenAnOlderAnswerArrivesLate()
    {
        // ann's answer is still on its way when the admin closes her popup and opens bob
        var annAnswer = new TaskCompletionSource<Result<BookingResponse.Index>>();
        _bookingService.PendingIndexAnswers.Enqueue(annAnswer.Task);
        var cut = Render<GuestList>();
        cut.FindAll(".guest-open")[0].Click();
        cut.Find(".guest-history-close").Click();
        cut.FindAll(".guest-open")[1].Click();

        cut.InvokeAsync(() => annAnswer.SetResult(Result.Success(new BookingResponse.Index { Bookings = [], TotalCount = 0 })));

        cut.Find("#guest-history-title").TextContent.ShouldBe("Bob Maes");
        cut.FindAll("a.guest-history-booking").Count.ShouldBe(3);
    }

    // ──────────────────────────────────────────────
    // GDPR erasure
    // ──────────────────────────────────────────────

    // bob's row, his stays are over, ann stays now
    private static AngleSharp.Dom.IElement EraseButtonOf(IRenderedComponent<GuestList> cut, string name)
        => cut.FindAll("tr.guest-row").Single(x => x.TextContent.Contains(name)).QuerySelector(".guest-erase")!;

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
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("The personal data of Bob Maes is deleted.");
    }

    [Fact]
    public void ReloadTheListAfterTheErasure()
    {
        var cut = Render<GuestList>();
        EraseButtonOf(cut, "Bob Maes").Click();
        _guestService.IndexAnswer = Result.Success(new GuestResponse.Index { Guests = [], TotalCount = 0 });

        cut.Find(".guest-erase-confirm").Click();

        cut.FindAll("tr.guest-row").ShouldBeEmpty();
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

        cut.Find(".guest-erase-panel .inline-alert-message").TextContent.ShouldBe("This guest has a stay now or later, cancel it before erasing the guest.");
        cut.FindAll(".guest-erase-panel").Count.ShouldBe(1);
    }
}
