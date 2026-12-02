namespace Rise.Shared.Media;

/// <summary>
/// media data sent from the server to the client
/// </summary>
public static class MediaDto
{
    /// <summary>
    /// one image of the library, without its bytes, the browser loads them with <see cref="Url"/>
    /// </summary>
    public class Index
    {
        /// <summary>id of the image in the database</summary>
        public required int Id { get; set; }

        /// <summary>name of the uploaded file, eg pool.jpg</summary>
        public required string FileName { get; set; }

        /// <summary>image/jpeg, image/png or image/webp</summary>
        public required string ContentType { get; set; }

        /// <summary>size of the file</summary>
        public required int SizeInBytes { get; set; }

        /// <summary>url to put in an img tag or a photo field, eg api/media/12</summary>
        public required string Url { get; set; }

        /// <summary>when the image was uploaded, in utc</summary>
        public required DateTime UploadedAt { get; set; }
    }
}
