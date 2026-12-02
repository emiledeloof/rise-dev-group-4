using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Reviews;

namespace Rise.Persistence.Configurations.Reviews;

/// <summary>
/// Specific configuration for <see cref="PlaceRating"/>.
/// </summary>
internal class PlaceRatingConfiguration : EntityConfiguration<PlaceRating>
{
    public override void Configure(EntityTypeBuilder<PlaceRating> builder)
    {
        base.Configure(builder);
        // 0.0 to 5.0, Google sends one decimal
        builder.Property(x => x.Rating).IsRequired().HasPrecision(2, 1);
        builder.Property(x => x.GoogleMapsUrl).HasMaxLength(Review.UrlMaxLength);
    }
}
