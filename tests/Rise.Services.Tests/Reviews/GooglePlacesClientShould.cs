using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Rise.Services.Reviews.Google;

namespace Rise.Services.Tests.Reviews;

/// <summary>
/// tests for <see cref="GooglePlacesClient"/>, the call to the Place Details (New) api
/// </summary>
public class GooglePlacesClientShould
{
    private const string SampleAnswer = """
        {
          "rating": 4.8,
          "userRatingCount": 112,
          "googleMapsUri": "https://maps.google.com/?cid=123",
          "reviews": [
            {
              "name": "places/abc/reviews/r1",
              "relativePublishTimeDescription": "a month ago",
              "rating": 5,
              "text": { "text": "Lovely stay.", "languageCode": "en" },
              "originalText": { "text": "Soggiorno bellissimo.", "languageCode": "it" },
              "authorAttribution": {
                "displayName": "Giulia",
                "uri": "https://www.google.com/maps/contrib/1",
                "photoUri": "https://lh3.googleusercontent.com/a/1"
              },
              "publishTime": "2026-05-01T10:15:30.123456789Z"
            }
          ]
        }
        """;

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }

    private static (GooglePlacesClient Client, FakeHandler Handler) Create(
        HttpStatusCode status = HttpStatusCode.OK, string body = SampleAnswer, string? apiKey = "test-key", string? placeId = "abc")
    {
        var handler = new FakeHandler(status, body);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(GooglePlacesClient.BaseAddress) };
        var options = Options.Create(new GooglePlacesOptions { PlaceId = placeId, ApiKey = apiKey });
        return (new GooglePlacesClient(httpClient, options), handler);
    }

    [Fact]
    public async Task SendTheKeyAndFieldMaskInTheHeaders()
    {
        var (client, handler) = Create();

        await client.GetPlaceDetailsAsync();

        handler.Request!.RequestUri!.ToString().ShouldBe("https://places.googleapis.com/v1/places/abc");
        handler.Request.Headers.GetValues("X-Goog-Api-Key").Single().ShouldBe("test-key");
        handler.Request.Headers.GetValues("X-Goog-FieldMask").Single().ShouldBe("rating,userRatingCount,googleMapsUri,reviews");
        // ! the key never goes in the url
        handler.Request.RequestUri.Query.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReadTheRatingAndReviews()
    {
        var (client, _) = Create();

        var result = await client.GetPlaceDetailsAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Rating.ShouldBe(4.8m);
        result.Value.UserRatingCount.ShouldBe(112);
        result.Value.GoogleMapsUri.ShouldBe("https://maps.google.com/?cid=123");
        var review = result.Value.Reviews!.Single();
        review.Name.ShouldBe("places/abc/reviews/r1");
        review.OriginalText!.Text.ShouldBe("Soggiorno bellissimo.");
        review.AuthorAttribution!.DisplayName.ShouldBe("Giulia");
        review.PublishTime!.Value.UtcDateTime.Date.ShouldBe(new DateTime(2026, 5, 1));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ReturnAnErrorWhenGoogleRefuses(HttpStatusCode status)
    {
        var (client, _) = Create(status, """{ "error": { "message": "API key not valid." } }""");

        var result = await client.GetPlaceDetailsAsync();

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnAnErrorForInvalidJson()
    {
        var (client, _) = Create(body: "not json");

        var result = await client.GetPlaceDetailsAsync();

        result.IsSuccess.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null, "abc")]
    [InlineData("key", null)]
    [InlineData(" ", "abc")]
    public async Task NotCallGoogleWhenNotConfigured(string? apiKey, string? placeId)
    {
        var (client, handler) = Create(apiKey: apiKey, placeId: placeId);

        var result = await client.GetPlaceDetailsAsync();

        result.IsSuccess.ShouldBeFalse();
        handler.Request.ShouldBeNull();
    }
}
