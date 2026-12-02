using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Persistence;

namespace Rise.Services.Reviews.Google;

/// <summary>
/// copies the reviews and rating of the estate from Google into the db, run by the ReviewSyncWorker of the server
/// </summary>
public interface IReviewSyncService
{
    /// <summary>
    /// adds the new reviews, updates the edited ones and removes the shown ones Google no longer sends,
    /// the ones the admin hid or deleted are redacted and kept so the choice of the admin survives
    /// an error leaves the db as it was
    /// </summary>
    Task<Result> SyncAsync(CancellationToken ctx = default);
}

/// <summary>
/// keeps as little Google content as possible: each sync replaces the previous copy (see the Places API policies)
/// running it twice gives the same result, so several servers syncing at once do no harm
/// </summary>
public class ReviewSyncService(ApplicationDbContext dbContext, IGooglePlacesClient googlePlaces) : IReviewSyncService
{
    public async Task<Result> SyncAsync(CancellationToken ctx = default)
    {
        var detailsResult = await googlePlaces.GetPlaceDetailsAsync(ctx);
        if (!detailsResult.IsSuccess)
            return Result.Error(new ErrorList(detailsResult.Errors));

        var details = detailsResult.Value;
        var incoming = ToReviews(details.Reviews ?? []);
        var incomingIds = incoming.Select(r => r.ExternalId).ToList();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ctx);

        var missing = dbContext.Reviews
            .Where(r => r.Source == ReviewSource.Google && !incomingIds.Contains(r.ExternalId!));

        // ! Google sends at most 5 reviews, so a missing review may only be left out for now and come back later
        // a shown review has no admin choice to remember: a real delete and not the soft delete of the trigger
        // (ExecuteDelete skips the change tracker), so no Google text stays in the db once Google no longer sends it
        var removed = await missing
            .Where(r => r.IsPublished && !r.IsDeleted)
            .ExecuteDeleteAsync(ctx);

        // a review the admin hid keeps its row so it comes back hidden, but without its Google content (see Review.Redact)
        // the ones the admin deleted are already redacted and also keep their row, so they never come back
        var hiddenToRedact = await missing
            .Where(r => !r.IsPublished && !r.IsDeleted
                && (r.AuthorName != Review.RedactedPlaceholder || r.Text != Review.RedactedPlaceholder))
            .ToListAsync(ctx);
        foreach (var review in hiddenToRedact)
            review.Redact();

        var existing = await dbContext.Reviews
            .Where(r => r.Source == ReviewSource.Google)
            .ToDictionaryAsync(r => r.ExternalId!, ctx);

        var added = 0;
        foreach (var review in incoming)
        {
            if (existing.TryGetValue(review.ExternalId, out var saved))
            {
                // * deleted by the admin, only its external id is kept so it is not added again, never filled again with Google content
                if (saved.IsDeleted)
                    continue;

                // a hidden review redacted while Google left it out gets its content back and stays hidden
                saved.UpdateContent(review.AuthorName, review.Rating, review.Text, review.PublishedAt,
                    review.AuthorUrl, review.LanguageCode);
                continue;
            }

            dbContext.Reviews.Add(new Review(ReviewSource.Google, review.AuthorName, review.Rating, review.Text, review.PublishedAt,
                review.ExternalId, review.AuthorUrl, review.LanguageCode));
            added++;
        }

        await UpdatePlaceRatingAsync(details, ctx);

        await dbContext.SaveChangesAsync(ctx);
        await transaction.CommitAsync(ctx);

        // * Google sent / kept tells apart "Google has no reviews" and "the reviews were skipped", see the skipped warnings
        Log.Information("Google reviews synced: Google sent {Received}, {Kept} kept, {Added} added, {Updated} updated, {Removed} removed, {Redacted} hidden redacted, rating {Rating} ({RatingCount})",
            details.Reviews?.Count ?? 0, incoming.Count, added, incoming.Count - added, removed, hiddenToRedact.Count, details.Rating, details.UserRatingCount);
        return Result.Success();
    }

    // the overall rating, 0 ratings when Google has none so the pages show no badge
    private async Task UpdatePlaceRatingAsync(GooglePlaceDetails details, CancellationToken ctx)
    {
        var rating = Math.Clamp(details.Rating ?? 0m, 0m, 5m);
        var count = Math.Max(details.UserRatingCount ?? 0, 0);
        var mapsUrl = IsHttpsUrl(details.GoogleMapsUri) ? details.GoogleMapsUri : null;
        var now = DateTime.UtcNow;

        var placeRating = await dbContext.PlaceRatings.SingleOrDefaultAsync(p => p.Id == PlaceRating.SingletonId, ctx);
        if (placeRating is null)
            dbContext.PlaceRatings.Add(new PlaceRating(rating, count, mapsUrl, now));
        else
            placeRating.Update(rating, count, mapsUrl, now);
    }

    // the Google reviews we can show, a review without text or with invalid data is skipped and not a reason to stop the sync
    private static List<IncomingReview> ToReviews(IEnumerable<GoogleReview> reviews)
    {
        var result = new List<IncomingReview>();

        foreach (var review in reviews)
        {
            var text = review.OriginalText?.Text ?? review.Text?.Text;
            var authorName = review.AuthorAttribution?.DisplayName;

            if (string.IsNullOrWhiteSpace(review.Name)
                || string.IsNullOrWhiteSpace(text)
                || string.IsNullOrWhiteSpace(authorName)
                || review.Rating is < Review.MinRating or > Review.MaxRating
                || review.PublishTime is null
                || text.Trim().Length > Review.TextMaxLength
                || authorName.Trim().Length > Review.AuthorNameMaxLength
                || review.Name.Trim().Length > Review.ExternalIdMaxLength)
            {
                Log.Warning("Google review {ReviewName} skipped, it has no text or invalid data", review.Name);
                continue;
            }

            // same review twice in one answer, keep the first
            if (result.Any(r => r.ExternalId == review.Name.Trim()))
                continue;

            result.Add(new IncomingReview(
                review.Name.Trim(),
                authorName,
                review.Rating,
                text,
                review.PublishTime.Value.UtcDateTime,
                HttpsUrlOrNull(review.AuthorAttribution?.Uri),
                review.OriginalText?.Text is not null ? review.OriginalText.LanguageCode : review.Text?.LanguageCode));
        }

        return result;
    }

    // Google may send a url without scheme (//www.google.com/...), anything else than https is dropped
    private static string? HttpsUrlOrNull(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var trimmed = url.Trim();
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
            trimmed = "https:" + trimmed;

        return IsHttpsUrl(trimmed) && trimmed.Length <= Review.UrlMaxLength ? trimmed : null;
    }

    private static bool IsHttpsUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private sealed record IncomingReview(
        string ExternalId,
        string AuthorName,
        int Rating,
        string Text,
        DateTime PublishedAt,
        string? AuthorUrl,
        string? LanguageCode);
}
