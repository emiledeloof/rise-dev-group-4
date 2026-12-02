using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Services.Reviews.Google;

namespace Rise.Services.IntegrationTests.Reviews;

[Collection(DatabaseCollection.Name)]
public class ReviewSyncServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateTimeOffset PublishTime = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // fake Google, each test chooses the answer
    private sealed class FakeGooglePlaces(Result<GooglePlaceDetails> answer) : IGooglePlacesClient
    {
        public Task<Result<GooglePlaceDetails>> GetPlaceDetailsAsync(CancellationToken ctx = default) => Task.FromResult(answer);
    }

    private static GoogleReview GoogleReview(string id, string text = "Lovely stay.", int rating = 5, string author = "Anna",
        string? authorUri = "https://www.google.com/maps/contrib/1") => new()
        {
            Name = $"places/abc/reviews/{id}",
            Rating = rating,
            OriginalText = new GoogleLocalizedText { Text = text, LanguageCode = "en" },
            AuthorAttribution = new GoogleAuthorAttribution
            {
                DisplayName = author,
                Uri = authorUri,
            },
            PublishTime = PublishTime,
        };

    private static GooglePlaceDetails Details(params GoogleReview[] reviews) => new()
    {
        Rating = 4.8m,
        UserRatingCount = 112,
        GoogleMapsUri = "https://maps.google.com/?cid=1",
        Reviews = reviews,
    };

    private async Task<Result> SyncAsync(Result<GooglePlaceDetails> answer)
    {
        await using var dbContext = database.CreateDbContext();
        return await new ReviewSyncService(dbContext, new FakeGooglePlaces(answer)).SyncAsync();
    }

    private async Task<List<Review>> SavedReviewsAsync()
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Reviews.OrderBy(r => r.ExternalId).ToListAsync();
    }

    [Fact]
    public async Task AddTheNewGoogleReviews()
    {
        var result = await SyncAsync(Details(GoogleReview("1"), GoogleReview("2", author: "Marc")));

        result.IsSuccess.ShouldBeTrue();
        var saved = await SavedReviewsAsync();
        saved.Select(r => r.AuthorName).ShouldBe(["Anna", "Marc"]);
        saved.ShouldAllBe(r => r.Source == ReviewSource.Google && r.IsPublished);
        saved[0].ExternalId.ShouldBe("places/abc/reviews/1");
        saved[0].PublishedAt.ShouldBe(PublishTime.UtcDateTime);
    }

    [Fact]
    public async Task UpdateAnEditedReview()
    {
        await SyncAsync(Details(GoogleReview("1")));

        await SyncAsync(Details(GoogleReview("1", text: "Even better the second time.", rating: 4)));

        var saved = (await SavedReviewsAsync()).Single();
        saved.Text.ShouldBe("Even better the second time.");
        saved.Rating.ShouldBe(4);
    }

    [Fact]
    public async Task RemoveTheReviewsGoogleNoLongerSends()
    {
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));

        await SyncAsync(Details(GoogleReview("2")));

        // ! a real delete, no soft deleted row keeps the Google text
        await using var dbContext = database.CreateDbContext();
        (await dbContext.Reviews.IgnoreQueryFilters().Select(r => r.ExternalId).ToListAsync())
            .ShouldBe(["places/abc/reviews/2"]);
    }

    [Fact]
    public async Task KeepTheReviewsWhenGoogleFails()
    {
        await SyncAsync(Details(GoogleReview("1")));

        var result = await SyncAsync(Result.Error("Google Places answered 500."));

        result.IsSuccess.ShouldBeFalse();
        (await SavedReviewsAsync()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task LeaveTheDirectReviewsUntouched()
    {
        await using (var dbContext = database.CreateDbContext())
        {
            dbContext.Reviews.Add(new Review(ReviewSource.Direct, "Lukas", 5, "Wunderschön.", PublishTime.UtcDateTime));
            await dbContext.SaveChangesAsync();
        }

        await SyncAsync(Details());

        (await SavedReviewsAsync()).Single().AuthorName.ShouldBe("Lukas");
    }

    [Fact]
    public async Task SkipAReviewWithoutText()
    {
        var starsOnly = GoogleReview("2") with { OriginalText = null, Text = null };

        await SyncAsync(Details(GoogleReview("1"), starsOnly));

        (await SavedReviewsAsync()).Select(r => r.ExternalId).ShouldBe(["places/abc/reviews/1"]);
    }

    [Fact]
    public async Task UseTheTranslatedTextWhenThereIsNoOriginal()
    {
        var review = GoogleReview("1") with
        {
            OriginalText = null,
            Text = new GoogleLocalizedText { Text = "Translated.", LanguageCode = "fr" },
        };

        await SyncAsync(Details(review));

        var saved = (await SavedReviewsAsync()).Single();
        saved.Text.ShouldBe("Translated.");
        saved.LanguageCode.ShouldBe("fr");
    }

    [Fact]
    public async Task CompleteAnAuthorUrlWithoutScheme()
    {
        await SyncAsync(Details(GoogleReview("1", authorUri: "//www.google.com/maps/contrib/1")));

        (await SavedReviewsAsync()).Single().AuthorUrl.ShouldBe("https://www.google.com/maps/contrib/1");
    }

    [Fact]
    public async Task DropAUrlThatIsNotHttps()
    {
        await SyncAsync(Details(GoogleReview("1", authorUri: "javascript:alert(1)")));

        (await SavedReviewsAsync()).Single().AuthorUrl.ShouldBeNull();
    }

    [Fact]
    public async Task SaveAndUpdateTheGoogleRating()
    {
        await SyncAsync(Details());
        await SyncAsync(Details() with { Rating = 4.9m, UserRatingCount = 120 });

        await using var dbContext = database.CreateDbContext();
        var rating = await dbContext.PlaceRatings.SingleAsync();
        rating.Rating.ShouldBe(4.9m);
        rating.RatingCount.ShouldBe(120);
        rating.GoogleMapsUrl.ShouldBe("https://maps.google.com/?cid=1");
    }

    [Fact]
    public async Task GiveTheSameResultWhenRunTwice()
    {
        var details = Details(GoogleReview("1"), GoogleReview("2"));

        await SyncAsync(details);
        await SyncAsync(details);

        (await SavedReviewsAsync()).Count.ShouldBe(2);
    }

    // with the trigger of the server, the delete of a Google review is a soft delete like in production
    private async Task DeleteAsAdminAsync(string externalId)
    {
        await using var dbContext = database.CreateDbContext(useTriggers: true);
        var review = await dbContext.Reviews.SingleAsync(r => r.ExternalId == externalId);
        (await new Rise.Services.Reviews.ReviewService(dbContext).DeleteAsync(review.Id)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task NotAddAgainAReviewTheAdminDeleted()
    {
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));
        await DeleteAsAdminAsync("places/abc/reviews/1");

        await SyncAsync(Details(GoogleReview("1", text: "Edited on Google."), GoogleReview("2")));

        var saved = await SavedReviewsAsync();
        saved.Count.ShouldBe(2);
        var deleted = saved.Single(r => r.ExternalId == "places/abc/reviews/1");
        deleted.IsDeleted.ShouldBeTrue();
        // * a deleted review stays redacted, the edit on Google does not bring its content back
        deleted.IsRedacted.ShouldBeTrue();
        deleted.AuthorUrl.ShouldBeNull();
    }

    [Fact]
    public async Task KeepADeletedReviewDeletedWhenGoogleLeavesItOutForAWhile()
    {
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));
        await DeleteAsAdminAsync("places/abc/reviews/1");

        // * Google sends at most 5 reviews, a missing review may come back later
        await SyncAsync(Details(GoogleReview("2")));
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));

        var deleted = (await SavedReviewsAsync()).Single(r => r.ExternalId == "places/abc/reviews/1");
        deleted.IsDeleted.ShouldBeTrue();
        deleted.IsPublished.ShouldBeFalse();
        deleted.IsRedacted.ShouldBeTrue();
    }

    private async Task HideAsAdminAsync(string externalId)
    {
        await using var dbContext = database.CreateDbContext(useTriggers: true);
        var review = await dbContext.Reviews.SingleAsync(r => r.ExternalId == externalId);
        (await new Rise.Services.Reviews.ReviewService(dbContext).UnpublishAsync(review.Id)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task RedactAHiddenReviewGoogleLeavesOut()
    {
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));
        await HideAsAdminAsync("places/abc/reviews/1");

        await SyncAsync(Details(GoogleReview("2")));

        var hidden = (await SavedReviewsAsync()).Single(r => r.ExternalId == "places/abc/reviews/1");
        hidden.IsDeleted.ShouldBeFalse();
        hidden.IsPublished.ShouldBeFalse();
        // ! no Google text stays in the db while Google does not send the review
        hidden.IsRedacted.ShouldBeTrue();
        hidden.AuthorUrl.ShouldBeNull();
    }

    [Fact]
    public async Task KeepAHiddenReviewHiddenWhenItReappears()
    {
        await SyncAsync(Details(GoogleReview("1"), GoogleReview("2")));
        await HideAsAdminAsync("places/abc/reviews/1");
        await SyncAsync(Details(GoogleReview("2")));

        await SyncAsync(Details(GoogleReview("1", text: "Back on Google."), GoogleReview("2")));

        var saved = await SavedReviewsAsync();
        saved.Count.ShouldBe(2);
        var hidden = saved.Single(r => r.ExternalId == "places/abc/reviews/1");
        hidden.IsPublished.ShouldBeFalse();
        hidden.IsRedacted.ShouldBeFalse();
        hidden.Text.ShouldBe("Back on Google.");
        hidden.AuthorName.ShouldBe("Anna");
    }

    [Fact]
    public async Task KeepAHiddenReviewHidden()
    {
        await SyncAsync(Details(GoogleReview("1")));
        await using (var dbContext = database.CreateDbContext())
        {
            (await dbContext.Reviews.SingleAsync()).Unpublish();
            await dbContext.SaveChangesAsync();
        }

        await SyncAsync(Details(GoogleReview("1", text: "Edited on Google.")));

        (await SavedReviewsAsync()).Single().IsPublished.ShouldBeFalse();
    }
}
