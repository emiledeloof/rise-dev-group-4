using Rise.Shared.Reviews;
using Shouldly;

namespace Rise.Client.Reviews;

/// <summary>
/// tests for <see cref="ReviewCard"/>, one guest review
/// </summary>
public class ReviewCardShould : BunitContext
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void FillAsManyStarsAsTheRating(int rating)
    {
        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, FakeReviewService.Review(1, rating)));

        cut.FindAll(".review-star").Count.ShouldBe(5);
        cut.FindAll(".review-star.is-filled").Count.ShouldBe(rating);
        cut.Find(".review-stars").GetAttribute("aria-label").ShouldBe($"{rating} out of 5 stars");
    }

    [Fact]
    public void ShowTheTextAndAuthor()
    {
        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, FakeReviewService.Review(7)));

        cut.Find(".review-text").TextContent.ShouldBe("Review text 7.");
        cut.Find(".review-text").GetAttribute("lang").ShouldBe("en");
        cut.Find(".review-author-name").TextContent.ShouldBe("Guest 7");
    }

    [Fact]
    public void LinkTheAuthorToTheProfileOfTheSource()
    {
        var review = FakeReviewService.Review(1, source: ReviewDto.Origin.Google, authorUrl: "https://www.google.com/maps/contrib/1");

        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, review));

        var link = cut.Find("a.review-author-name");
        link.GetAttribute("href").ShouldBe("https://www.google.com/maps/contrib/1");
        link.GetAttribute("rel").ShouldNotBeNull().ShouldContain("noopener");
        cut.Find(".review-source").TextContent.ShouldContain("Review on Google Maps");
    }

    [Fact]
    public void ShowNoGoogleAttributionForADirectReview()
    {
        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, FakeReviewService.Review(1)));

        cut.FindAll(".review-source").ShouldBeEmpty();
        cut.FindAll("a.review-author-name").ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheInitialWhenTheAuthorHasNoPhoto()
    {
        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, FakeReviewService.Review(1)));

        cut.Find(".review-avatar-initial").TextContent.ShouldBe("G");
    }

    [Fact]
    public void ShowThePhotoOfTheAuthor()
    {
        var review = FakeReviewService.Review(1, photoUrl: "https://lh3.googleusercontent.com/a/1");

        var cut = Render<ReviewCard>(p => p.Add(x => x.Review, review));

        cut.Find("img.review-avatar").GetAttribute("src").ShouldBe("https://lh3.googleusercontent.com/a/1");
        cut.FindAll(".review-avatar-initial").ShouldBeEmpty();
    }
}
