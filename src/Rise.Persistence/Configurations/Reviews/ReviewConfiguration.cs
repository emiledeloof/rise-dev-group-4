using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Reviews;

namespace Rise.Persistence.Configurations.Reviews;

/// <summary>
/// Specific configuration for <see cref="Review"/>.
/// </summary>
internal class ReviewConfiguration : EntityConfiguration<Review>
{
    public override void Configure(EntityTypeBuilder<Review> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Source).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ExternalId).HasMaxLength(Review.ExternalIdMaxLength);
        builder.Property(x => x.AuthorName).IsRequired().HasMaxLength(Review.AuthorNameMaxLength);
        builder.Property(x => x.AuthorUrl).HasMaxLength(Review.UrlMaxLength);
        builder.Property(x => x.Text).IsRequired().HasMaxLength(Review.TextMaxLength);
        builder.Property(x => x.LanguageCode).HasMaxLength(Review.LanguageCodeMaxLength);
        // ! no database default, ef would skip a false value on insert and the default would publish the review

        // the sync finds a Google review back by its id, never twice the same one (postgres allows many nulls for the direct reviews)
        builder.HasIndex(x => x.ExternalId).IsUnique();
        // the pages only read the published reviews, newest first
        builder.HasIndex(x => new { x.IsPublished, x.PublishedAt });

        // a guest reviews their stay once, the index also stops 2 requests sent at the same time
        // ! a booking is never deleted for real (soft delete), restrict keeps a review from losing its stay
        builder.HasOne(x => x.Booking)
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.BookingId).IsUnique();
    }
}
