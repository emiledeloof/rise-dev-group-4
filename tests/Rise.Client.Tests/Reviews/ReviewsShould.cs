using Shouldly;

namespace Rise.Client.Reviews;

/// <summary>
/// tests for the <see cref="Reviews"/> page, all the published guest reviews
/// </summary>
public class ReviewsShould : BunitContext
{
    private readonly FakeReviewService _reviewService = new();

    public ReviewsShould()
    {
        Services.AddSingleton<Rise.Shared.Reviews.IReviewService>(_reviewService);
    }

    [Fact]
    public void ShowThePublishedReviews()
    {
        var cut = Render<Reviews>();

        cut.FindAll(".review-author-name").Select(x => x.TextContent).ShouldBe(["Guest 1", "Guest 2", "Guest 3"]);
        cut.Find(".reviews-sort").TextContent.ShouldBe("Newest reviews first");
    }

    [Fact]
    public void AskForTheFirstPage()
    {
        Render<Reviews>();

        var request = _reviewService.Requests.Single();
        request.Skip.ShouldBe(0);
        request.Take.ShouldBe(Reviews.PageSize);
    }

    [Fact]
    public void ShowAnEmptyStateWhenThereAreNoReviews()
    {
        _reviewService.AllReviews = [];

        var cut = Render<Reviews>();

        cut.FindAll(".review-card").ShouldBeEmpty();
        cut.Find(".reviews-empty").TextContent.ShouldContain("No guest reviews have been published yet.");
        cut.FindAll(".reviews-sort").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnErrorWhenTheReviewsCannotBeLoaded()
    {
        _reviewService.Error = "The server answered 500.";

        var cut = Render<Reviews>();

        cut.FindAll(".review-card").ShouldBeEmpty();
        cut.Find(".reviews-state-message").TextContent.ShouldBe("Our guest reviews could not be loaded right now.");
        cut.FindAll(".reviews-empty").ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheGoogleRating()
    {
        _reviewService.Rating = 4.8m;
        _reviewService.RatingCount = 112;
        _reviewService.GoogleMapsUrl = "https://maps.google.com/?cid=1";

        var cut = Render<Reviews>();

        cut.Find(".reviews-rating-value").TextContent.ShouldBe("4.8");
        cut.Find(".reviews-rating-count").TextContent.ShouldBe("112 reviews on Google");
        cut.Find(".reviews-google-link").GetAttribute("href").ShouldBe("https://maps.google.com/?cid=1");
    }

    [Fact]
    public void ShowNoRatingWhenGoogleHasNone()
    {
        var cut = Render<Reviews>();

        // * never a made up 0.0
        cut.FindAll(".reviews-rating").ShouldBeEmpty();
        cut.FindAll(".reviews-google-link").ShouldBeEmpty();
    }

    [Fact]
    public void LoadTheNextPageOnLoadMore()
    {
        _reviewService.AllReviews = Enumerable.Range(1, Reviews.PageSize + 2).Select(id => FakeReviewService.Review(id)).ToList();
        var cut = Render<Reviews>();
        cut.FindAll(".review-card").Count.ShouldBe(Reviews.PageSize);

        cut.Find(".reviews-actions button").Click();

        cut.FindAll(".review-card").Count.ShouldBe(Reviews.PageSize + 2);
        _reviewService.Requests[1].Skip.ShouldBe(Reviews.PageSize);
        // all loaded, no btn anymore
        cut.FindAll(".reviews-actions button").ShouldBeEmpty();
    }

    [Fact]
    public void HideLoadMoreWhenAllReviewsAreShown()
    {
        var cut = Render<Reviews>();

        cut.FindAll(".reviews-actions button").ShouldBeEmpty();
    }
}
