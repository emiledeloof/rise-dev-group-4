using Ardalis.Result;
using Rise.Client.Reviews;
using Rise.Shared.Bookings;
using Rise.Shared.Reviews;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for the booking page of the guest, see Bookings/GuestDetails.razor
/// </summary>
public class GuestDetailsShould : BunitContext
{
    private readonly FakeBookingService _bookingService = new();

    public GuestDetailsShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBookingService>(_bookingService);
        // the review of the stay is a part of the page
        Services.AddSingleton<IReviewService>(new FakeReviewService());
    }

    private static BookingDto.GuestDetail Booking() => new()
    {
        BookingNumber = "20261012-SVM-000042",
        Status = BookingStatus.Paid,
        CheckIn = new DateOnly(2026, 10, 14),
        CheckOut = new DateOnly(2026, 10, 17),
        Adults = 2,
        Rooms =
        [
            new BookingDto.GuestRoomDto { Id = 1, RoomName = "Vigna Suite", Total = 420m },
        ],
        Extras = [new BookingDto.ExtraDto { Description = "Breakfast · 3 nights × 2 guests", Total = 72m }],
        PaidAmount = 492m,
    };

    private const string Token = "0123456789abcdef0123456789abcdef";

    private IRenderedComponent<GuestDetails> SubmitEmail(string email)
    {
        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, Token));
        cut.Find("#guest-booking-email").Change(email);
        cut.Find("form").Submit();
        return cut;
    }

    [Fact]
    public void HideTheBookingUntilTheEmailIsEntered()
    {
        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, Token));

        cut.FindAll(".guest-booking-details").ShouldBeEmpty();
        _bookingService.GuestDetailRequests.ShouldBeEmpty();
    }

    [Fact]
    public void NotAskTheServerWithoutAnEmail()
    {
        var cut = SubmitEmail("");

        _bookingService.GuestDetailRequests.ShouldBeEmpty();
        cut.WaitForElement(".help.is-danger").TextContent.ShouldBe("Please enter your email address.");
    }

    [Fact]
    public void NotAskTheServerWithAnInvalidEmail()
    {
        var cut = SubmitEmail("marie");

        _bookingService.GuestDetailRequests.ShouldBeEmpty();
        cut.WaitForElement(".help.is-danger").TextContent.ShouldBe("Please enter a valid email address.");
    }

    [Fact]
    public void ShowAllBookingDetailsForTheRightEmail()
    {
        _bookingService.GuestDetailAnswer = Result.Success(Booking());

        var cut = SubmitEmail("marie@example.com");

        _bookingService.GuestDetailRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Token.ShouldBe(Token),
            x => x.Email.ShouldBe("marie@example.com"));
        cut.Find(".guest-booking-stay").TextContent.ShouldContain("14 Oct 2026");
        cut.Find(".guest-booking-stay").TextContent.ShouldContain("3 nights");
        cut.Find(".guest-booking-guests").TextContent.ShouldBe("2 guests");
        cut.Find(".guest-booking-room").TextContent.ShouldContain("Vigna Suite");
        cut.Find(".guest-booking-extra").TextContent.ShouldContain("Breakfast");
        cut.Find(".guest-booking-total dd").TextContent.ShouldBe("€492.00");
        cut.Find(".guest-booking-payment").TextContent.Trim().ShouldBe("Paid · €492.00");
        cut.Find(".guest-booking-status").TextContent.ShouldBe("Confirmed");
    }

    [Fact]
    public void HideTheFormOnceTheBookingIsShown()
    {
        _bookingService.GuestDetailAnswer = Result.Success(Booking());

        var cut = SubmitEmail("marie@example.com");

        cut.Find(".guest-booking-details");
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnErrorForAWrongEmail()
    {
        var cut = SubmitEmail("wrong@example.com");

        cut.FindAll(".guest-booking-details").ShouldBeEmpty();
        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not find your booking");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef")]
    [InlineData("not-a-token-not-a-token-not-a-to")]
    public void ExplainWhatIsWrongWithoutAValidLink(string? token)
    {
        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, token));

        cut.Find(".guest-booking-link-error").TextContent.ShouldContain("link from your confirmation");
        cut.FindAll("form").ShouldBeEmpty();
        _bookingService.GuestDetailRequests.ShouldBeEmpty();
    }

    // ── cancel ──────────────────────────────────────────────────────────────

    /// <summary>
    /// 3 guests in the suite (sleeps 2) and the single (sleeps 1), both can still be cancelled
    /// </summary>
    private static BookingDto.GuestDetail BookingWithTwoRooms()
    {
        var booking = Booking();
        booking.Adults = 3;
        booking.Rooms[0].MaxGuests = 2;
        booking.Rooms.Add(new BookingDto.GuestRoomDto
        {
            Id = 2,
            RoomName = "Garden Single",
            Total = 240m,
            MaxGuests = 1,
        });
        booking.CancellableRoomIds = [1, 2];
        return booking;
    }

    private static void Click(IRenderedComponent<GuestDetails> cut, string text)
        => cut.FindAll("button").Single(x => x.TextContent.Contains(text)).Click();

    [Fact]
    public void ExplainWhyThereIsNoCancelButton()
    {
        _bookingService.GuestDetailAnswer = Result.Success(Booking());

        var cut = SubmitEmail("marie@example.com");

        cut.FindAll(".guest-booking-cancel").ShouldBeEmpty();
        var closed = cut.Find(".guest-booking-cancel-closed");
        closed.TextContent.ShouldContain("can no longer be cancelled online");
        closed.QuerySelector("a")!.GetAttribute("href").ShouldBe("contact");
    }

    [Fact]
    public void NotExplainTheMissingButtonOfACancelledBooking()
    {
        var booking = Booking();
        booking.Status = BookingStatus.Cancelled;
        _bookingService.GuestDetailAnswer = Result.Success(booking);

        var cut = SubmitEmail("marie@example.com");

        cut.FindAll(".guest-booking-cancel-closed").ShouldBeEmpty();
    }

    [Fact]
    public void CancelTheOnlyRoomAfterConfirming()
    {
        var booking = Booking();
        booking.CancellableRoomIds = [1];
        _bookingService.GuestDetailAnswer = Result.Success(booking);
        var cancelled = Booking();
        cancelled.Status = BookingStatus.Cancelled;
        _bookingService.GuestCancelAnswer = Result.Success(cancelled);
        var cut = SubmitEmail("marie@example.com");

        cut.Find(".guest-booking-cancel").TextContent.ShouldContain("13 Oct 2026");
        Click(cut, "Cancel selected rooms");
        _bookingService.GuestCancelRequests.ShouldBeEmpty();
        Click(cut, "Yes, cancel");

        _bookingService.GuestCancelRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Token.ShouldBe(Token),
            x => x.Email.ShouldBe("marie@example.com"),
            x => x.BookingRoomIds.ShouldBe([1]),
            x => x.Adults.ShouldBeNull());
        cut.Find(".guest-booking-cancel-done").TextContent.ShouldContain("Your cancellation is confirmed");
        cut.Find(".guest-booking-status").TextContent.ShouldBe("Cancelled");
        cut.FindAll(".guest-booking-cancel").ShouldBeEmpty();
        cut.FindAll(".guest-booking-cancel-closed").ShouldBeEmpty();
    }

    /// <summary>
    /// seen on 1 Oct: the suite gives 50 pct back until 7 Oct, its full refund has passed, the single is non-refundable
    /// </summary>
    private static BookingDto.GuestDetail BookingWithRefund()
    {
        var booking = BookingWithTwoRooms();
        booking.Today = new DateOnly(2026, 10, 1);
        booking.RefundableAmount = 492m;
        booking.Rooms[0].RefundAmount = 210m;
        booking.Rooms[0].RefundDeadlines =
        [
            new BookingDto.RefundDeadlineDto { Until = new DateOnly(2026, 9, 14), Percent = 100 },
            new BookingDto.RefundDeadlineDto { Until = new DateOnly(2026, 10, 7), Percent = 50 },
        ];
        return booking;
    }

    [Fact]
    public void ShowTheRefundOfTheSelectedRooms()
    {
        _bookingService.GuestDetailAnswer = Result.Success(BookingWithRefund());
        var cut = SubmitEmail("marie@example.com");
        cut.FindAll(".guest-booking-refund").ShouldBeEmpty();

        cut.FindAll(".guest-booking-cancel-room input")[0].Change(true);

        // an estimate, the admin decides the real refund
        cut.Find(".guest-booking-refund").TextContent.ShouldContain("Expected refund");
        cut.Find(".guest-booking-refund-note").TextContent.ShouldContain("the estate will review your refund");
        cut.Find(".guest-booking-refund").TextContent.ShouldContain("01 Oct 2026");
        cut.Find(".guest-booking-refund").TextContent.ShouldContain("€210.00");
        cut.FindAll(".guest-booking-refund-capped").ShouldBeEmpty();
        cut.Find(".guest-booking-refund-extras");
        Click(cut, "Cancel selected rooms");
        cut.Find(".guest-booking-cancel-confirm .guest-booking-refund").TextContent.ShouldContain("€210.00");
    }

    [Fact]
    public void ShowNoMoreRefundThanWasPaid()
    {
        var booking = BookingWithRefund();
        booking.RefundableAmount = 0m;
        _bookingService.GuestDetailAnswer = Result.Success(booking);
        var cut = SubmitEmail("marie@example.com");

        cut.FindAll(".guest-booking-cancel-room input")[0].Change(true);

        cut.Find(".guest-booking-refund").TextContent.ShouldContain("€0.00");
        cut.Find(".guest-booking-refund-capped");
    }

    [Theory]
    [InlineData("2026-09-14", "Until 14 Sep 2026: 100 %", 0)]
    [InlineData("2026-10-07", "Until 07 Oct 2026: 50 %", 1)]
    [InlineData("2026-10-08", "After 07 Oct 2026: no refund", 2)]
    public void ShowAllRefundDeadlinesAndTheCurrentOne(string today, string current, int passed)
    {
        var booking = BookingWithRefund();
        booking.Today = DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture);
        _bookingService.GuestDetailAnswer = Result.Success(booking);

        var cut = SubmitEmail("marie@example.com");

        cut.FindAll(".guest-booking-deadline").Count.ShouldBe(3);
        cut.FindAll(".guest-booking-deadline.is-current").ShouldHaveSingleItem().TextContent.ShouldContain(current);
        cut.FindAll(".guest-booking-deadline").Count(x => x.TextContent.Contains("back (passed)")).ShouldBe(passed);
        cut.Find("p.guest-booking-deadlines").TextContent.ShouldContain("Non-refundable");
    }

    [Fact]
    public void KeepTheBookingWhenTheGuestChangesTheirMind()
    {
        var booking = Booking();
        booking.CancellableRoomIds = [1];
        _bookingService.GuestDetailAnswer = Result.Success(booking);
        var cut = SubmitEmail("marie@example.com");

        Click(cut, "Cancel selected rooms");
        Click(cut, "Keep my booking");

        _bookingService.GuestCancelRequests.ShouldBeEmpty();
        cut.Find(".guest-booking-cancel-rooms");
    }

    [Fact]
    public void AskTheNewNumberOfGuestsWhenTheyNoLongerFit()
    {
        _bookingService.GuestDetailAnswer = Result.Success(BookingWithTwoRooms());
        _bookingService.GuestCancelAnswer = Result.Success(Booking());
        var cut = SubmitEmail("marie@example.com");
        cut.FindAll("#guest-booking-cancel-adults").ShouldBeEmpty();

        // the single left sleeps 1 of the 3 guests
        cut.FindAll(".guest-booking-cancel-room input")[0].Change(true);

        cut.Find(".guest-booking-cancel-adults .help").TextContent.ShouldContain("at most 1 guests");
        cut.Find("#guest-booking-cancel-adults").GetAttribute("value").ShouldBe("1");
        Click(cut, "Cancel selected rooms");
        Click(cut, "Yes, cancel");
        _bookingService.GuestCancelRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.BookingRoomIds.ShouldBe([1]),
            x => x.Adults.ShouldBe(1));
    }

    [Fact]
    public void NotAskTheNumberOfGuestsWhenEveryRoomIsCancelled()
    {
        _bookingService.GuestDetailAnswer = Result.Success(BookingWithTwoRooms());
        var cut = SubmitEmail("marie@example.com");

        cut.FindAll(".guest-booking-cancel-room input")[0].Change(true);
        cut.FindAll(".guest-booking-cancel-room input")[1].Change(true);

        cut.FindAll("#guest-booking-cancel-adults").ShouldBeEmpty();
    }

    [Fact]
    public void ExplainWhenTheBookingCanNoLongerBeCancelled()
    {
        var booking = Booking();
        booking.CancellableRoomIds = [1];
        _bookingService.GuestDetailAnswer = Result.Success(booking);
        _bookingService.GuestCancelAnswer = Result.Conflict("too late");
        var cut = SubmitEmail("marie@example.com");

        Click(cut, "Cancel selected rooms");
        Click(cut, "Yes, cancel");

        cut.Find(".guest-booking-cancel .inline-alert.is-error").TextContent.ShouldContain("can no longer be cancelled online");
        cut.FindAll(".guest-booking-cancel-done").ShouldBeEmpty();
    }
}
