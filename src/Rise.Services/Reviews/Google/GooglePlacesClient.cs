using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Rise.Services.Reviews.Google;

/// <summary>
/// reads the rating and reviews of the estate from Google
/// </summary>
public interface IGooglePlacesClient
{
    /// <summary>
    /// the rating, count, maps url and at most 5 reviews of the place, an error when Google can't be reached
    /// </summary>
    Task<Result<GooglePlaceDetails>> GetPlaceDetailsAsync(CancellationToken ctx = default);
}

/// <summary>
/// Place Details (New) over http, see https://developers.google.com/maps/documentation/places/web-service/place-details
/// </summary>
public class GooglePlacesClient(HttpClient httpClient, IOptions<GooglePlacesOptions> options) : IGooglePlacesClient
{
    public const string BaseAddress = "https://places.googleapis.com/";

    // only these fields are asked, Google bills by the fields in the mask
    public const string FieldMask = "rating,userRatingCount,googleMapsUri,reviews";

    public async Task<Result<GooglePlaceDetails>> GetPlaceDetailsAsync(CancellationToken ctx = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
            return Result.Error("The Google Places API is not configured.");

        // * the key goes in a header and not in the url, so it never ends up in a log of the url
        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/places/{Uri.EscapeDataString(settings.PlaceId!.Trim())}");
        request.Headers.Add("X-Goog-Api-Key", settings.ApiKey!.Trim());
        request.Headers.Add("X-Goog-FieldMask", FieldMask);

        try
        {
            using var response = await httpClient.SendAsync(request, ctx);
            if (!response.IsSuccessStatusCode)
            {
                // Google says why in the body, eg "Places API (New) has not been used in project ..." or "API key not valid", never the key itself
                Log.Warning("Google Places answered {StatusCode} for the place details: {GoogleError}",
                    (int)response.StatusCode, await ReadErrorMessageAsync(response, ctx));
                return Result.Error($"Google Places answered {(int)response.StatusCode}.");
            }

            var details = await response.Content.ReadFromJsonAsync<GooglePlaceDetails>(ctx);
            return details is null
                ? Result.Error("Google Places sent an empty answer.")
                : Result.Success(details);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !ctx.IsCancellationRequested))
        {
            // timeout or network or invalid json, the sync keeps the reviews it already has
            Log.Warning(ex, "Could not read the place details from Google Places");
            return Result.Error("Google Places could not be reached.");
        }
    }

    // error.status and error.message of the Google error body, eg PERMISSION_DENIED: API key not valid, cut so a weird body can't flood the log
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken ctx)
    {
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ctx));
            var error = document.RootElement.GetProperty("error");
            var status = error.TryGetProperty("status", out var s) ? s.GetString() : null;
            var message = error.TryGetProperty("message", out var m) ? m.GetString() : null;
            var text = $"{status}: {message}";
            return text.Length > 500 ? text[..500] : text;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "no error details";
        }
    }
}
