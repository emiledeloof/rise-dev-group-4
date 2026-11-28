using Rise.Domain.Reviews;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Services.Reviews;
using Rise.Shared.Reviews;

namespace Rise.Services.IntegrationTests.Reviews;

[Collection(DatabaseCollection.Name)]
public class ReviewServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateTime Today = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task ArrangeAsync(params object[] entities)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    private static Review Direct(string author, int daysAgo, int rating = 5) =>
        new(ReviewSource.Direct, author, rating, $"Text of {author}.", Today.AddDays(-daysAgo));

    private async Task<ReviewResponse.List> ListAsync(int skip = 0, int take = 20)
    {
        await using var dbContext = database.CreateDbContext();
        var result = await new ReviewService(dbContext).GetListAsync(new ReviewRequest.List { Skip = skip, Take = take });
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    [Fact]
    public async Task ReturnTheNewestReviewsFirst()
    {
        await ArrangeAsync(Direct("Old", 30), Direct("New", 1), Direct("Middle", 10));

        var response = await ListAsync();

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["New", "Middle", "Old"]);
        response.TotalCount.ShouldBe(3);
    }

    [Fact]
    public async Task OnlyReturnPublishedReviews()
    {
        var hidden = Direct("Hidden", 1);
        hidden.Unpublish();
        await ArrangeAsync(hidden, Direct("Shown", 2));

        var response = await ListAsync();

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["Shown"]);
        response.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task IgnoreDeletedReviews()
    {
        var deleted = Direct("Deleted", 1);
        await ArrangeAsync(deleted, Direct("Kept", 2));
        await using (var dbContext = database.CreateDbContext())
        {
            // the trigger turns the remove into IsDeleted = true
            dbContext.Reviews.Remove(await dbContext.Reviews.FindAsync(deleted.Id) ?? throw new InvalidOperationException());
            await dbContext.SaveChangesAsync();
        }

        var response = await ListAsync();

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["Kept"]);
        response.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task PageWithSkipAndTake()
    {
        await ArrangeAsync(Direct("A", 1), Direct("B", 2), Direct("C", 3), Direct("D", 4), Direct("E", 5));

        var response = await ListAsync(skip: 2, take: 2);

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["C", "D"]);
        response.TotalCount.ShouldBe(5);
    }

    [Fact]
    public async Task ReturnAnEmptyListAndNoRatingWhenThereAreNoReviews()
    {
        var response = await ListAsync();

        // a success and not a NotFound, so the pages show their empty state and not an error
        response.Reviews.ShouldBeEmpty();
        response.TotalCount.ShouldBe(0);
        response.Rating.ShouldBeNull();
        response.RatingCount.ShouldBeNull();
        response.GoogleMapsUrl.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnTheGoogleRating()
    {
        await ArrangeAsync(new PlaceRating(4.8m, 112, "https://maps.google.com/?cid=1", Today));

        var response = await ListAsync();

        response.Rating.ShouldBe(4.8m);
        response.RatingCount.ShouldBe(112);
        response.GoogleMapsUrl.ShouldBe("https://maps.google.com/?cid=1");
    }

    [Fact]
    public async Task ReturnNoRatingWhenGoogleHasNoRatings()
    {
        await ArrangeAsync(new PlaceRating(0m, 0, "https://maps.google.com/?cid=1", Today));

        var response = await ListAsync();

        // * never a 0.0 badge
        response.Rating.ShouldBeNull();
        response.RatingCount.ShouldBeNull();
    }

    [Fact]
    public async Task SendTheAttributionOfAGoogleReview()
    {
        await ArrangeAsync(new Review(ReviewSource.Google, "Giulia", 4, "Bello.", Today, "places/abc/reviews/1",
            "https://www.google.com/maps/contrib/1", "https://lh3.googleusercontent.com/a/1", "it"));

        var review = (await ListAsync()).Reviews.Single();

        review.Source.ShouldBe(ReviewDto.Origin.Google);
        review.AuthorUrl.ShouldBe("https://www.google.com/maps/contrib/1");
        review.AuthorPhotoUrl.ShouldBe("https://lh3.googleusercontent.com/a/1");
        review.LanguageCode.ShouldBe("it");
        review.Rating.ShouldBe(4);
    }
}
