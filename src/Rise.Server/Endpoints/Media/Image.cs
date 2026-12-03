using Rise.Services.Media;

namespace Rise.Server.Endpoints.Media;

/// <summary>
/// serves an image of the library to the browser, public because the guests see it on the site
/// </summary>
// * the url is api/media/{id}, the value saved in a photo field of a room type or a page
public class Image(MediaFileReader reader) : EndpointWithoutRequest
{
    // an id always keeps the same bytes, a new image gets a new id, so the browser can keep it for a long time
    private const string CacheControl = "public, max-age=604800";

    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/media/{mediaId:int}");
        AllowAnonymous();
    }

    /// <summary>
    /// the bytes with their own type, 404 for an unknown or deleted image
    /// </summary>
    public override async Task HandleAsync(CancellationToken ct)
    {
        var result = await reader.GetAsync(Route<int>("mediaId"), ct);
        if (!result.IsSuccess)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        var file = result.Value;
        HttpContext.Response.Headers.CacheControl = CacheControl;

        // no file name, so the browser shows the image instead of downloading it
        await Send.BytesAsync(
            file.Content,
            contentType: file.ContentType,
            lastModified: new DateTimeOffset(DateTime.SpecifyKind(file.UploadedAt, DateTimeKind.Utc)),
            cancellation: ct);
    }
}
