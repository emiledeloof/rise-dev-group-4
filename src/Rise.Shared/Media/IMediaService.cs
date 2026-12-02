namespace Rise.Shared.Media;

/// <summary>
/// contract of the media library, the server implements it with the database, the client with http
/// </summary>
public interface IMediaService
{
    /// <summary>
    /// all images that are not deleted, newest first, without their bytes
    /// </summary>
    Task<Result<MediaResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// stores a jpg, png or webp image, invalid when the bytes are not one of these images
    /// </summary>
    Task<Result<MediaResponse.Upload>> UploadAsync(MediaRequest.Upload request, CancellationToken ctx = default);

    /// <summary>
    /// removes an image from the library, conflict while a room type or a page still shows it
    /// </summary>
    Task<Result> DeleteAsync(int mediaId, CancellationToken ctx = default);
}
