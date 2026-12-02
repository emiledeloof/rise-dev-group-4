using Destructurama.Attributed;

namespace Rise.Shared.Media;

/// <summary>
/// requests sent by the media library
/// </summary>
public static class MediaRequest
{
    /// <summary>biggest image accepted, same limit as the database, 10 MB</summary>
    public const int MaxSizeInBytes = 10 * 1024 * 1024;

    /// <summary>message shown when the file is bigger than <see cref="MaxSizeInBytes"/></summary>
    public const string TooBigMessage = "The image cannot be bigger than 10 MB.";

    /// <summary>message shown when the file is not one of the accepted images</summary>
    public const string NotAnImageMessage = "This file is not a JPG, PNG or WebP image.";

    /// <summary>
    /// one image picked by the admin on their computer
    /// </summary>
    public class Upload
    {
        /// <summary>name of the file, eg pool.jpg</summary>
        public string FileName { get; set; } = string.Empty;

        /// <summary>the bytes of the file, sent as base64 in the json</summary>
        // ! never logged, the request logger would write the whole image in the logs
        [NotLogged]
        public byte[] Content { get; set; } = [];

        /// <summary>
        /// checked on the client before the upload, then again on the server
        /// </summary>
        public class Validator : AbstractValidator<Upload>
        {
            /// <summary>
            /// a name, a size under the limit and the bytes of a jpg, png or webp image
            /// </summary>
            public Validator()
            {
                RuleFor(x => x.FileName)
                    .NotEmpty()
                    .WithMessage("The file has no name.")
                    .MaximumLength(255)
                    .WithMessage("The file name cannot exceed 255 characters.");

                RuleFor(x => x.Content)
                    .NotEmpty()
                    .WithMessage("The file is empty.")
                    .Must(content => content.Length <= MaxSizeInBytes)
                    .WithMessage(TooBigMessage)
                    .Must(content => ImageSignature.DetectContentType(content) is not null)
                    .WithMessage(NotAnImageMessage);
            }
        }
    }
}
