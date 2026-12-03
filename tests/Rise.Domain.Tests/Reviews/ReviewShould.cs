using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Reviews;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Reviews;

/// <summary>
/// tests for <see cref="Review"/>, the guest reviews of the landing and reviews pages
/// </summary>
public class ReviewShould
{
    private static readonly DateTime PublishedAt = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

    private static Review Google(string? authorUrl = "https://www.google.com/maps/contrib/1") =>
        new(ReviewSource.Google, "Anna", 5, "Lovely stay.", PublishedAt, "places/abc/reviews/1", authorUrl, "en");

    [Fact]
    public void BePublishedWhenCreated()
    {
        var review = Google();

        review.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public void TrimTheAuthorAndText()
    {
        var review = new Review(ReviewSource.Direct, "  Anna  ", 4, "  Lovely stay.  ", PublishedAt);

        review.AuthorName.ShouldBe("Anna");
        review.Text.ShouldBe("Lovely stay.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void RejectARatingOutsideOneToFive(int rating)
    {
        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Direct, "Anna", rating, "Lovely stay.", PublishedAt));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireAText(string text)
    {
        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Direct, "Anna", 5, text, PublishedAt));
    }

    [Fact]
    public void RequireAnAuthorName()
    {
        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Direct, " ", 5, "Lovely stay.", PublishedAt));
    }

    [Fact]
    public void RejectATooLongText()
    {
        var text = new string('a', Review.TextMaxLength + 1);

        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Direct, "Anna", 5, text, PublishedAt));
    }

    [Fact]
    public void RejectALocalPublishDate()
    {
        var local = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Local);

        // * postgres timestamp with time zone only takes utc
        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Direct, "Anna", 5, "Lovely stay.", local));
    }

    [Fact]
    public void RequireAnExternalIdForAGoogleReview()
    {
        Should.Throw<ArgumentException>(() => new Review(ReviewSource.Google, "Anna", 5, "Lovely stay.", PublishedAt));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://www.google.com/maps/contrib/1")]
    [InlineData("/relative")]
    public void RejectAnAuthorUrlThatIsNotHttps(string url)
    {
        // ! the url ends up in an href, so no script or plain http url from the source
        Should.Throw<ArgumentException>(() => Google(authorUrl: url));
    }

    [Fact]
    public void KeepNoUrlWhenTheSourceHasNone()
    {
        var review = Google(authorUrl: " ");

        review.AuthorUrl.ShouldBeNull();
    }

    [Fact]
    public void TakeTheLatestContentFromTheSource()
    {
        var review = Google();
        var editedAt = PublishedAt.AddDays(3);

        review.UpdateContent("Anna B.", 4, "Still lovely.", editedAt, null, "it");

        review.AuthorName.ShouldBe("Anna B.");
        review.Rating.ShouldBe(4);
        review.Text.ShouldBe("Still lovely.");
        review.PublishedAt.ShouldBe(editedAt);
        review.LanguageCode.ShouldBe("it");
        review.ExternalId.ShouldBe("places/abc/reviews/1");
    }

    [Fact]
    public void HideAndShowAgain()
    {
        var review = Google();

        review.Unpublish();
        review.IsPublished.ShouldBeFalse();

        review.Publish();
        review.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public void ClearThePersonalDataWhenRedacted()
    {
        var review = Google();

        review.Redact();

        review.AuthorName.ShouldBe(Review.RedactedPlaceholder);
        review.Text.ShouldBe(Review.RedactedPlaceholder);
        review.AuthorUrl.ShouldBeNull();
        review.LanguageCode.ShouldBeNull();
        review.IsPublished.ShouldBeFalse();
        review.IsRedacted.ShouldBeTrue();
        // * the sync finds it back with its external id
        review.ExternalId.ShouldBe("places/abc/reviews/1");
    }

    [Fact]
    public void KeepTheStayOfARedactedGuestReview()
    {
        var review = Review.ForStay(Stay(), CheckOutDay, "Jan", 5, "Un sogno.", PublishedAt);

        review.Redact();

        review.IsRedacted.ShouldBeTrue();
        review.LanguageCode.ShouldBeNull();
        // * the booking stays, so the guest can't review the same stay again
        review.Booking.ShouldNotBeNull();
    }

    // 2 nights at 100 in october 2026, in italian
    private static Booking Stay(decimal paid = 200m)
    {
        var booking = new Booking("20261006-0042",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2, language: "it");
        var room = new Room("101", new RoomType("Standard Room"));
        booking.AddRoom(room, room.RoomType.AddRate("Standard", 100m));
        if (paid > 0)
            booking.AddPayment(paid).MarkAsPaid(PublishedAt);
        return booking;
    }

    private static readonly DateOnly CheckOutDay = new(2026, 10, 12);

    [Fact]
    public void KeepAGuestReviewHiddenUntilAnAdminPublishesIt()
    {
        var booking = Stay();

        var review = Review.ForStay(booking, CheckOutDay, " Jan ", 5, " A dream. ", PublishedAt);

        review.IsPublished.ShouldBeFalse();
        review.Source.ShouldBe(ReviewSource.Direct);
        review.Booking.ShouldBe(booking);
        review.AuthorName.ShouldBe("Jan");
        review.Text.ShouldBe("A dream.");
        review.LanguageCode.ShouldBe("it");
        review.ExternalId.ShouldBeNull();
    }

    [Fact]
    public void RefuseAGuestReviewBeforeTheCheckOutDay()
    {
        Should.Throw<InvalidOperationException>(() => Review.ForStay(Stay(), CheckOutDay.AddDays(-1), "Jan", 5, "A dream.", PublishedAt));
    }

    [Fact]
    public void RefuseAGuestReviewOfAStayThatIsNotFullyPaid()
    {
        Should.Throw<InvalidOperationException>(() => Review.ForStay(Stay(paid: 50m), CheckOutDay, "Jan", 5, "A dream.", PublishedAt));
    }
}
