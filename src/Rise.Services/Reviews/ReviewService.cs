using Microsoft.EntityFrameworkCore;
using Rise.Domain.Reviews;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Reviews;

namespace Rise.Services.Reviews;

/// <summary>
/// reads the published reviews for the landing page and the reviews page,
/// lets the guests review their stay and the admin decide which reviews are shown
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
                BookingNumber = r.BookingId == null ? null : r.Booking!.BookingNumber,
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

    /// <summary>
    /// the review a guest writes on their booking page, hidden until an admin publishes it
    /// a wrong link or email gives the same not found as the booking page, so nobody learns which links are real
    /// </summary>
    public async Task<Result<ReviewDto.Guest>> CreateGuestReviewAsync(ReviewRequest.GuestCreate request, CancellationToken ctx = default)
    {
        // only what Booking.CanBeReviewed reads: the rooms, the payments and the bill lines
        var booking = await dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Rooms)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .ForGuest(request)
            .SingleOrDefaultAsync(ctx);

        if (booking is null)
            return Result.NotFound();

        var today = EstateClock.Today();
        if (!booking.CanBeReviewed(today))
            return Result.Conflict("This stay can only be reviewed once it is over and fully paid.");

        if (await dbContext.Reviews.AnyAsync(x => x.BookingId == booking.Id, ctx))
            return Result.Conflict(AlreadyReviewed);

        var review = Review.ForStay(booking, today, request.AuthorName, request.Rating, request.Text, DateTime.UtcNow);
        dbContext.Reviews.Add(review);

        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateException)
        {
            // the unique index on BookingId, a 2nd request saved its review between the check and the save
            var reviewedMeanwhile = await dbContext.Reviews.AsNoTracking().AnyAsync(x => x.BookingId == booking.Id, CancellationToken.None);
            if (reviewedMeanwhile)
                return Result.Conflict(AlreadyReviewed);

            throw;
        }

        // ids only, the name and the text are personal data
        Log.Information("Booking {BookingId} reviewed by its guest, review {ReviewId} waits for an admin", booking.Id, review.Id);

        return Result.Success(new ReviewDto.Guest
        {
            Rating = review.Rating,
            Text = review.Text,
            AuthorName = review.AuthorName,
            IsPublished = review.IsPublished,
        });
    }

    private const string AlreadyReviewed = "This stay has already been reviewed.";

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
