using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Persistence;
using Rise.Shared.Reviews;

namespace Rise.Services.Reviews;

/// <summary>
/// reads the published reviews for the landing page and the reviews page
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
                AuthorPhotoUrl = r.AuthorPhotoUrl,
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
}
