using Ardalis.Result;
using Rise.Shared.Bookings;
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
            new BookingDto.BookingRoomDto
            {
                Id = 1, RoomId = 1, RoomNumber = "101", RoomName = "Vigna Suite",
                PricePerNight = 140m, Total = 420m,
            },
        ],
        Extras = [new BookingDto.ExtraDto { Description = "Breakfast · 3 nights × 2 guests", Total = 72m }],
        PaidAmount = 492m,
    };

    private const string Token = "0123456789abcdef0123456789abcdef";

    private IRenderedComponent<GuestDetails> SubmitEmail(string email)
    {
        var cut = Render<GuestDetails>();
        cut.Find("#guest-booking-number").Change("20261012-SVM-000042");
        cut.Find("#guest-booking-email").Change(email);
        cut.Find("form").Submit();
        return cut;
    }

    [Fact]
    public void HideTheBookingUntilTheEmailIsEntered()
    {
        var cut = Render<GuestDetails>();

        cut.FindAll(".guest-booking-details").ShouldBeEmpty();
        _bookingService.GuestDetailRequests.ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheBookingFromTheLinkWithoutAskingAnything()
    {
        _bookingService.GuestDetailAnswer = Result.Success(Booking());

        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, Token));

        _bookingService.GuestDetailTokens.ShouldHaveSingleItem().ShouldBe(Token);
        cut.WaitForElement(".guest-booking-details").TextContent.ShouldContain("20261012-SVM-000042");
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void LetTheGuestSearchWhenTheLinkIsNotValid()
    {
        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, Token));

        cut.WaitForElement(".guest-booking-hint").TextContent.ShouldContain("This link is not valid");
        cut.Find("#guest-booking-number").ShouldNotBeNull();
        cut.FindAll(".guest-booking-details").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnErrorWhenTheLinkCanNotBeLoaded()
    {
        _bookingService.GuestDetailAnswer = Result.Error();

        var cut = Render<GuestDetails>(p => p.Add(x => x.Token, Token));

        cut.WaitForElement(".guest-booking-error").TextContent.ShouldContain("could not load your booking");
        cut.FindAll("form").ShouldBeEmpty();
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
            x => x.BookingNumber.ShouldBe("20261012-SVM-000042"),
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
    public void FindTheBookingByTypedBookingNumberAndEmail()
    {
        _bookingService.GuestDetailAnswer = Result.Success(Booking());
        var cut = Render<GuestDetails>();

        cut.Find("#guest-booking-number").Change("20261012-SVM-000042");
        cut.Find("#guest-booking-email").Change("marie@example.com");
        cut.Find("form").Submit();

        _bookingService.GuestDetailRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.BookingNumber.ShouldBe("20261012-SVM-000042"),
            x => x.Email.ShouldBe("marie@example.com"));
        cut.Find(".guest-booking-details").TextContent.ShouldContain("20261012-SVM-000042");
    }

    [Fact]
    public void AskForTheBookingNumberWhenItIsNotInTheUrl()
    {
        var cut = Render<GuestDetails>();

        cut.Find("#guest-booking-email").Change("marie@example.com");
        cut.Find("form").Submit();

        _bookingService.GuestDetailRequests.ShouldBeEmpty();
        cut.WaitForElement(".help.is-danger").TextContent.ShouldBe("Please enter your booking number.");
    }

    [Fact]
    public void ShowAnErrorForAWrongEmail()
    {
        var cut = SubmitEmail("wrong@example.com");

        cut.FindAll(".guest-booking-details").ShouldBeEmpty();
        cut.Find(".guest-booking-error").TextContent.ShouldContain("could not find your booking");
    }
}
