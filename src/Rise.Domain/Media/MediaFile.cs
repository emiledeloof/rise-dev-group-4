namespace Rise.Domain.Media;

/// <summary>
/// an image of the media library, uploaded by an admin and shown on the public pages and room types
/// </summary>
// * the bytes are kept in the database, so the image survives a restart or a redeploy and every pod of the cluster serves it
public class MediaFile : Entity
{
    /// <summary>longest file name kept, longer names are refused</summary>
    public const int FileNameMaxLength = 255;

    /// <summary>biggest image accepted, 10 MB, enough for a photo of a phone</summary>
    public const int MaxSizeInBytes = 10 * 1024 * 1024;

    /// <summary>the only formats a browser shows everywhere, jpg, png and webp</summary>
    public static readonly IReadOnlyList<string> AllowedContentTypes = ["image/jpeg", "image/png", "image/webp"];

    private string _fileName = string.Empty;

    /// <summary>name of the file on the computer of the admin, without its folders, eg pool.jpg</summary>
    public string FileName
    {
        get => _fileName;
        private set
        {
            Guard.Against.NullOrWhiteSpace(value);
            // ! a browser can send the full path, eg C:\fakepath\pool.jpg, only the name is useful
            var name = value.Replace('\\', '/').Split('/').Last().Trim();
            Guard.Against.NullOrWhiteSpace(name, nameof(FileName));
            Guard.Against.StringTooLong(name, FileNameMaxLength, nameof(FileName));
            _fileName = name;
        }
    }

    /// <summary>mime type sent with the image, one of <see cref="AllowedContentTypes"/></summary>
    public string ContentType { get; private set; } = string.Empty;

    /// <summary>the image itself</summary>
    public byte[] Content { get; private set; } = [];

    /// <summary>size of <see cref="Content"/>, kept apart so the library can show it without loading the image</summary>
    public int SizeInBytes { get; private set; }

    /// <summary>entity framework core constructor</summary>
    private MediaFile()
    {
    }

    /// <summary>
    /// a new image, the caller checked the bytes really are an image of the given type
    /// </summary>
    public MediaFile(string fileName, string contentType, byte[] content)
    {
        FileName = fileName;

        Guard.Against.NullOrWhiteSpace(contentType);
        var type = contentType.Trim().ToLowerInvariant();
        if (!AllowedContentTypes.Contains(type))
            throw new ArgumentException($"Only {string.Join(", ", AllowedContentTypes)} images can be stored.", nameof(contentType));
        ContentType = type;

        Guard.Against.NullOrEmpty(content);
        Guard.Against.OutOfRange(content.Length, nameof(content), 1, MaxSizeInBytes);
        Content = content;
        SizeInBytes = content.Length;
    }
}
