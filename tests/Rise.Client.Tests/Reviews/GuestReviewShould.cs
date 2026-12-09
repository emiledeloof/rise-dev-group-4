using Ardalis.Result;
using Rise.Shared.Bookings;
using Rise.Shared.Reviews;
using Shouldly;

namespace Rise.Client.Reviews;

/// <summary>
/// tests for the review of the stay on the booking page of the guest, see Reviews/GuestReview.razor
/// </summary>
public class GuestReviewShould : BunitContext
{
    private const string Token = "0123456789abcdef0123456789abcdef";
    private const string Email = "marie@example.com";

    private readonly FakeReviewService _reviewService = new();

    public GuestReviewShould()
    {
        Services.AddSingleton<IReviewService>(_reviewService);
    }

    // a stay of 14 to 17 october 2026, today is the check-out day unless the test says otherwise
    private static BookingDto.GuestDetail Booking(bool canReview = true, DateOnly? today = null, string status = BookingStatus.Paid,
        ReviewDto.Guest? review = null) => new()
        {
            BookingNumber = "20261012-SVM-000042",
            Status = status,
            CheckIn = new DateOnly(2026, 10, 14),
            CheckOut = new DateOnly(2026, 10, 17),
            Adults = 2,
            Rooms = [new BookingDto.GuestRoomDto { Id = 1, RoomName = "Vigna Suite", Total = 420m }],
            PaidAmount = 420m,
            Today = today ?? new DateOnly(2026, 10, 17),
            CanReview = canReview,
            Review = review,
        };

    private IRenderedComponent<GuestReview> RenderFor(BookingDto.GuestDetail booking) =>
        Render<GuestReview>(p => p
            .Add(x => x.Booking, booking)
            .Add(x => x.Token, Token)
            .Add(x => x.Email, Email));

    private static void FillIn(IRenderedComponent<GuestReview> cut, int stars = 5, string text = "A dream among the vines.",
        string name = "Marie", bool consent = true)
    {
        cut.FindAll(".guest-review-star-option input")[stars - 1].Change(stars.ToString());
        // the form takes the text on change, like when the guest leaves the field
        cut.Find("#guest-review-text").Change(text);
        cut.Find("#guest-review-name").Change(name);
        cut.Find("#guest-review-consent").Change(consent);
    }

    [Fact]
    public void ShowTheFormWhenTheStayCanBeReviewed()
    {
        var cut = RenderFor(Booking());

        cut.Find(".guest-review-form");
        cut.FindAll(".guest-review-star-option").Count.ShouldBe(5);
    }

    [Fact]
    public void TellBeforeTheCheckOutDayThatTheReviewComesLater()
    {
        var cut = RenderFor(Booking(canReview: false, today: new DateOnly(2026, 10, 15)));

        cut.FindAll("form").ShouldBeEmpty();
        cut.Find(".guest-review-later").TextContent.ShouldContain("17 Oct 2026");
    }

    [Fact]
    public void ShowNothingWhenTheStayIsOverButCannotBeReviewed()
    {
        // eg not fully paid, the server said no
        var cut = RenderFor(Booking(canReview: false));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void ShowNothingForACancelledStay()
    {
        var cut = RenderFor(Booking(canReview: false, today: new DateOnly(2026, 10, 1), status: BookingStatus.Cancelled));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheReviewAlreadyWrittenInsteadOfTheForm()
    {
        var review = new ReviewDto.Guest { Rating = 4, Text = "Lovely breakfast.", AuthorName = "Marie", IsPublished = true };

        var cut = RenderFor(Booking(canReview: false, review: review));

        cut.FindAll("form").ShouldBeEmpty();
        cut.Find(".guest-review-quote").TextContent.ShouldBe("Lovely breakfast.");
        cut.FindAll(".guest-review-stars .is-filled").Count.ShouldBe(4);
        cut.Find(".guest-review-state").TextContent.ShouldContain("shown on our website");
    }

    [Fact]
    public void SendTheReviewWithTheLinkAndTheEmail()
    {
        var cut = RenderFor(Booking());

        FillIn(cut);
        cut.Find("form").Submit();

        _reviewService.GuestReviews.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            x => x.Token.ShouldBe(Token),
            x => x.Email.ShouldBe(Email),
            x => x.Rating.ShouldBe(5),
            x => x.Text.ShouldBe("A dream among the vines."),
            x => x.AuthorName.ShouldBe("Marie"),
            x => x.ConsentToPublish.ShouldBeTrue());
    }

    [Fact]
    public void ThankTheGuestAndSayTheReviewWaitsForApproval()
    {
        var cut = RenderFor(Booking());

        FillIn(cut);
        cut.Find("form").Submit();

        cut.FindAll("form").ShouldBeEmpty();
        cut.Find(".guest-review-quote").TextContent.ShouldBe("A dream among the vines.");
        cut.Find(".guest-review-state").TextContent.ShouldContain("before it appears");
    }

    [Fact]
    public void NotSendWithoutStars()
    {
        var cut = RenderFor(Booking());

        cut.Find("#guest-review-text").Change("A dream.");
        cut.Find("#guest-review-name").Change("Marie");
        cut.Find("#guest-review-consent").Change(true);
        cut.Find("form").Submit();

        _reviewService.GuestReviews.ShouldBeEmpty();
        cut.Find(".help.is-danger").TextContent.ShouldBe("Please choose between 1 and 5 stars.");
    }

    [Fact]
    public void NotSendWithoutConsent()
    {
        var cut = RenderFor(Booking());

        FillIn(cut, consent: false);
        cut.Find("form").Submit();

        _reviewService.GuestReviews.ShouldBeEmpty();
        cut.Find(".help.is-danger").TextContent.ShouldContain("may be shown on our website");
    }

    [Fact]
    public void ExplainWhenTheStayCanNoLongerBeReviewed()
    {
        _reviewService.GuestReviewFailure = ResultStatus.Conflict;
        var cut = RenderFor(Booking());

        FillIn(cut);
        cut.Find("form").Submit();

        cut.Find(".guest-review-error").TextContent.ShouldContain("can no longer be reviewed");
        // the text stays, the guest can copy it
        cut.Find("#guest-review-text").GetAttribute("value").ShouldBe("A dream among the vines.");
    }

    [Fact]
    public void ShowTheCharactersLeft()
    {
        var cut = RenderFor(Booking());

        cut.Find("#guest-review-text").Input("Calm.");

        cut.Find(".guest-review-counter").TextContent.ShouldBe($"5 / {ReviewRequest.GuestCreate.TextMaxLength}");
    }
}
