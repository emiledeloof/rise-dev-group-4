namespace Rise.Shared.Media;

/// <summary>
/// answers of the media endpoints
/// </summary>
public static class MediaResponse
{
    /// <summary>
    /// the whole library, newest first, no paging because an estate has a few hundred photos at most
    /// </summary>
    public class Index
    {
        /// <summary>images that are not deleted, newest first</summary>
        public required IReadOnlyList<MediaDto.Index> Files { get; init; }
    }

    /// <summary>
    /// the image that was just stored
    /// </summary>
    public class Upload
    {
        /// <summary>the new image, ready to be shown in the library</summary>
        public required MediaDto.Index File { get; init; }
    }
}
