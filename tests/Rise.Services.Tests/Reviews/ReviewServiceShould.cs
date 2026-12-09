using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Services.Tests.Infrastructure;
using Rise.Services.Reviews;
using Rise.Shared.Reviews;

namespace Rise.Services.Tests.Reviews;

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
            "https://www.google.com/maps/contrib/1", "it"));

        var review = (await ListAsync()).Reviews.Single();

        review.Source.ShouldBe(ReviewDto.Origin.Google);
        review.AuthorUrl.ShouldBe("https://www.google.com/maps/contrib/1");
        review.LanguageCode.ShouldBe("it");
        review.Rating.ShouldBe(4);
    }

    private static Review Google(string author, int daysAgo, string id) =>
        new(ReviewSource.Google, author, 5, $"Text of {author}.", Today.AddDays(-daysAgo), $"places/abc/reviews/{id}");

    private async Task<ReviewResponse.AdminList> AdminListAsync(int skip = 0, int take = 50)
    {
        await using var dbContext = database.CreateDbContext();
        var result = await new ReviewService(dbContext).GetAdminListAsync(new ReviewRequest.AdminList
        {
            Skip = skip,
            Take = take,
        });
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    // with the trigger of the server, a delete is a soft delete like in production
    private async Task<Result> ActAsync(Func<ReviewService, Task<Result>> act)
    {
        await using var dbContext = database.CreateDbContext();
        return await act(new ReviewService(dbContext));
    }

    [Fact]
    public async Task ListShownAndHiddenReviewsForTheAdmin()
    {
        var hidden = Direct("Hidden", 1);
        hidden.Unpublish();
        await ArrangeAsync(hidden, Direct("Shown", 2));

        var response = await AdminListAsync();

        response.Reviews.Select(r => (r.AuthorName, r.IsPublished)).ShouldBe([("Shown", true), ("Hidden", false)]);
        response.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task PutTheHiddenReviewsAtTheBackOfTheAdminList()
    {
        var newestHidden = Direct("NewestHidden", 1);
        newestHidden.Unpublish();
        var olderHidden = Direct("OlderHidden", 5);
        olderHidden.Unpublish();
        await ArrangeAsync(olderHidden, Direct("OldShown", 10), newestHidden, Direct("NewShown", 2));

        var response = await AdminListAsync();

        // shown first, newest first in each group
        response.Reviews.Select(r => r.AuthorName).ShouldBe(["NewShown", "OldShown", "NewestHidden", "OlderHidden"]);
    }

    [Fact]
    public async Task PageTheAdminList()
    {
        await ArrangeAsync(Direct("A", 1), Direct("B", 2), Direct("C", 3));

        var response = await AdminListAsync(skip: 1, take: 1);

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["B"]);
        response.TotalCount.ShouldBe(3);
    }

    [Fact]
    public async Task LeaveTheDeletedReviewsOutOfTheAdminList()
    {
        var deleted = Google("Deleted", 1, "1");
        await ArrangeAsync(deleted, Direct("Kept", 2));
        (await ActAsync(s => s.DeleteAsync(deleted.Id))).IsSuccess.ShouldBeTrue();

        var response = await AdminListAsync();

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["Kept"]);
    }

    [Fact]
    public async Task LeaveTheRedactedHiddenReviewsOutOfTheAdminList()
    {
        // what the sync keeps of a hidden review Google left out
        var redacted = Google("Gone", 1, "1");
        redacted.Redact();
        await ArrangeAsync(redacted, Direct("Kept", 2));

        var response = await AdminListAsync();

        response.Reviews.Select(r => r.AuthorName).ShouldBe(["Kept"]);
        response.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task HideAReviewFromTheGuests()
    {
        var review = Direct("Anna", 1);
        await ArrangeAsync(review);

        var result = await ActAsync(s => s.UnpublishAsync(review.Id));

        result.IsSuccess.ShouldBeTrue();
        (await ListAsync()).Reviews.ShouldBeEmpty();
    }

    [Fact]
    public async Task ShowAHiddenReviewAgain()
    {
        var review = Direct("Anna", 1);
        review.Unpublish();
        await ArrangeAsync(review);

        var result = await ActAsync(s => s.PublishAsync(review.Id));

        result.IsSuccess.ShouldBeTrue();
        (await ListAsync()).Reviews.Select(r => r.AuthorName).ShouldBe(["Anna"]);
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownReview()
    {
        (await ActAsync(s => s.PublishAsync(999))).Status.ShouldBe(ResultStatus.NotFound);
        (await ActAsync(s => s.UnpublishAsync(999))).Status.ShouldBe(ResultStatus.NotFound);
        (await ActAsync(s => s.DeleteAsync(999))).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundForADeletedReview()
    {
        var review = Google("Anna", 1, "1");
        await ArrangeAsync(review);
        await ActAsync(s => s.DeleteAsync(review.Id));

        (await ActAsync(s => s.PublishAsync(review.Id))).Status.ShouldBe(ResultStatus.NotFound);
        (await ActAsync(s => s.DeleteAsync(review.Id))).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task RedactAndSoftDeleteADirectReview()
    {
        var review = Direct("Anna", 1);
        await ArrangeAsync(review);

        var result = await ActAsync(s => s.DeleteAsync(review.Id));

        // ! the row stays, but not the name and the text of the guest
        result.IsSuccess.ShouldBeTrue();
        (await ListAsync()).Reviews.ShouldBeEmpty();
        await using var dbContext = database.CreateDbContext();
        var saved = await dbContext.Reviews.SingleAsync();
        saved.IsDeleted.ShouldBeTrue();
        saved.IsRedacted.ShouldBeTrue();
    }

    [Fact]
    public async Task SoftDeleteAGoogleReviewSoTheSyncKnowsIt()
    {
        var review = Google("Anna", 1, "1");
        await ArrangeAsync(review);

        var result = await ActAsync(s => s.DeleteAsync(review.Id));

        result.IsSuccess.ShouldBeTrue();
        (await ListAsync()).Reviews.ShouldBeEmpty();
        await using var dbContext = database.CreateDbContext();
        var saved = await dbContext.Reviews.SingleAsync();
        saved.IsDeleted.ShouldBeTrue();
        saved.ExternalId.ShouldNotBeNull();
    }

    [Fact]
    public async Task ClearThePersonalDataOfADeletedGoogleReview()
    {
        var review = new Review(ReviewSource.Google, "Anna", 5, "Lovely stay.", Today.AddDays(-1), "places/abc/reviews/1",
            "https://www.google.com/maps/contrib/1", "en");
        await ArrangeAsync(review);

        await ActAsync(s => s.DeleteAsync(review.Id));

        await using var dbContext = database.CreateDbContext();
        var saved = await dbContext.Reviews.SingleAsync();
        saved.AuthorName.ShouldBe(Review.RedactedPlaceholder);
        saved.Text.ShouldBe(Review.RedactedPlaceholder);
        saved.AuthorUrl.ShouldBeNull();
        saved.LanguageCode.ShouldBeNull();
    }
}
