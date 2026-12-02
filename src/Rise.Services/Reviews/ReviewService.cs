using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Persistence;
using Rise.Shared.Reviews;

namespace Rise.Services.Reviews;

/// <summary>
/// reads the published reviews for the landing page and the reviews page,
/// and lets the admin decide which reviews are shown
/// </summary>
public class ReviewService(ApplicationDbContext dbContext) : IReviewService
{
    /// <summary>
    /// one page of the published reviews, newest first, with the total and the Google rating
    /// </summary>
    public async Task<Result<ReviewResponse.List>> GetListAsync(ReviewRequest.List request, CancellationToken ctx = default)
    {
        // * no global query filter on IsDeleted yet, so filtered here
        var published = dbContext.Reviews
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.IsPublished);

        var totalCount = await published.CountAsync(ctx);

        var reviews = await published
            .OrderByDescending(r => r.PublishedAt)
            .ThenByDescending(r => r.Id) // same date, stable order between the pages
            .Skip(request.Skip)
            .Take(request.Take)
            .Select(r => new ReviewDto.Summary
            {
                Id = r.Id,
                Source = r.Source == ReviewSource.Google ? ReviewDto.Origin.Google : ReviewDto.Origin.Direct,
                AuthorName = r.AuthorName,
                AuthorUrl = r.AuthorUrl,
                Rating = r.Rating,
                Text = r.Text,
                LanguageCode = r.LanguageCode,
                PublishedAt = r.PublishedAt,
            })
            .ToListAsync(ctx);

        var placeRating = await dbContext.PlaceRatings
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.Id == PlaceRating.SingletonId)
            .SingleOrDefaultAsync(ctx);

        // no rating yet on Google means no badge at all, never a 0.0
        var hasRating = placeRating is { RatingCount: > 0 };

        return Result.Success(new ReviewResponse.List
        {
            Reviews = reviews,
            TotalCount = totalCount,
            Rating = hasRating ? placeRating!.Rating : null,
            RatingCount = hasRating ? placeRating!.RatingCount : null,
            GoogleMapsUrl = placeRating?.GoogleMapsUrl,
        });
    }

    /// <summary>
    /// one page of all the reviews, the shown ones first and the hidden ones at the back, newest first in each, with the total
    /// </summary>
    public async Task<Result<ReviewResponse.AdminList>> GetAdminListAsync(ReviewRequest.AdminList request, CancellationToken ctx = default)
    {
        // * a hidden Google review that Google left out is redacted by the sync, nothing to show until Google sends it again
        var query = dbContext.Reviews
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .Where(r => r.Source != ReviewSource.Google
                || r.AuthorName != Review.RedactedPlaceholder
                || r.Text != Review.RedactedPlaceholder);

        var totalCount = await query.CountAsync(ctx);

        var reviews = await query
            .OrderByDescending(r => r.IsPublished) // true first, the hidden reviews at the back
            .ThenByDescending(r => r.PublishedAt)
            .ThenByDescending(r => r.Id)
            .Skip(request.Skip)
            .Take(request.Take)
            .Select(r => new ReviewDto.Admin
            {
                Id = r.Id,
                Source = r.Source == ReviewSource.Google ? ReviewDto.Origin.Google : ReviewDto.Origin.Direct,
                AuthorName = r.AuthorName,
                Rating = r.Rating,
                Text = r.Text,
                LanguageCode = r.LanguageCode,
                PublishedAt = r.PublishedAt,
                IsPublished = r.IsPublished,
            })
            .ToListAsync(ctx);

        return Result.Success(new ReviewResponse.AdminList
        {
            Reviews = reviews,
            TotalCount = totalCount,
        });
    }

    /// <summary>
    /// shows the review on the homepage and the reviews page
    /// </summary>
    public Task<Result> PublishAsync(int reviewId, CancellationToken ctx = default)
        => ChangePublishedAsync(reviewId, true, ctx);

    /// <summary>
    /// hides the review from the guests, the sync of Google never shows it again on its own
    /// </summary>
    public Task<Result> UnpublishAsync(int reviewId, CancellationToken ctx = default)
        => ChangePublishedAsync(reviewId, false, ctx);

    /// <summary>
    /// a direct review is deleted for real, a Google review is redacted and soft deleted so the sync knows it and does not add it again
    /// </summary>
    public async Task<Result> DeleteAsync(int reviewId, CancellationToken ctx = default)
    {
        var review = await dbContext.Reviews
            .FirstOrDefaultAsync(r => r.Id == reviewId && !r.IsDeleted, ctx);

        if (review is null)
            return Result.NotFound($"Review with id '{reviewId}' was not found.");

        if (review.Source == ReviewSource.Direct)
        {
            // ! ExecuteDelete skips the trigger, so no soft deleted row keeps the text of the guest
            await dbContext.Reviews.Where(r => r.Id == reviewId).ExecuteDeleteAsync(ctx);
        }
        else
        {
            // ! only the external id is needed to keep the sync from adding it again, the personal data goes
            review.Redact();
            // the trigger turns the remove into IsDeleted = true and saves the redacted columns with it
            dbContext.Reviews.Remove(review);
            await dbContext.SaveChangesAsync(ctx);
        }

        Log.Information("Review {ReviewId} ({Source}) deleted by an admin", reviewId, review.Source);
        return Result.Success();
    }

    private async Task<Result> ChangePublishedAsync(int reviewId, bool isPublished, CancellationToken ctx)
    {
        var review = await dbContext.Reviews
            .FirstOrDefaultAsync(r => r.Id == reviewId && !r.IsDeleted, ctx);

        if (review is null)
            return Result.NotFound($"Review with id '{reviewId}' was not found.");

        if (isPublished)
            review.Publish();
        else
            review.Unpublish();

        await dbContext.SaveChangesAsync(ctx);
        return Result.Success();
    }
}
