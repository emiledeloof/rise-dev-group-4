namespace Rise.Shared.Media;

/// <summary>
/// address of an image of the media library, the same on the server and in the client
/// </summary>
public static class MediaUrls
{
    /// <summary>start of every media url, relative like images/rooms/..., so it works under any base address</summary>
    public const string Prefix = "api/media/";

    /// <summary>url that serves the image, eg api/media/12, stored as is in a photo field</summary>
    public static string For(int mediaId) => $"{Prefix}{mediaId}";
}
