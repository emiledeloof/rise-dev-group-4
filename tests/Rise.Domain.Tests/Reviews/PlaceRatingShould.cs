using Rise.Domain.Reviews;

namespace Rise.Domain.Tests.Reviews;

/// <summary>
/// tests for <see cref="PlaceRating"/>, the overall Google rating of the estate
/// </summary>
public class PlaceRatingShould
{
    private static readonly DateTime FetchedAt = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void BeTheOnlyRowOfItsTable()
    {
        var rating = new PlaceRating(4.8m, 112, "https://maps.google.com/?cid=1", FetchedAt);

        rating.Id.ShouldBe(PlaceRating.SingletonId);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(5.1)]
    public void RejectARatingOutsideZeroToFive(decimal value)
    {
        Should.Throw<ArgumentException>(() => new PlaceRating(value, 1, null, FetchedAt));
    }

    [Fact]
    public void RejectANegativeCount()
    {
        Should.Throw<ArgumentException>(() => new PlaceRating(4m, -1, null, FetchedAt));
    }

    [Fact]
    public void RejectAMapsUrlThatIsNotHttps()
    {
        Should.Throw<ArgumentException>(() => new PlaceRating(4m, 1, "javascript:alert(1)", FetchedAt));
    }

    [Fact]
    public void TakeTheLatestRating()
    {
        var rating = new PlaceRating(4.5m, 10, null, FetchedAt);

        rating.Update(4.7m, 12, "https://maps.google.com/?cid=1", FetchedAt.AddDays(1));

        rating.Rating.ShouldBe(4.7m);
        rating.RatingCount.ShouldBe(12);
        rating.GoogleMapsUrl.ShouldBe("https://maps.google.com/?cid=1");
    }
}
