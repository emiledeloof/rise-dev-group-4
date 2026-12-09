using Destructurama.Attributed;
using Rise.Shared.Common;

namespace Rise.Shared.Legal;

/// <summary>
/// requests sent by the legal part of the content manager
/// </summary>
public static class LegalDocumentRequest
{
    /// <summary>biggest pdf accepted, same limit as the database, 10 MB</summary>
    public const int MaxSizeInBytes = 10 * 1024 * 1024;

    /// <summary>longest file name kept</summary>
    public const int FileNameMaxLength = 255;

    /// <summary>extensions the file picker offers</summary>
    public const string AcceptedExtensions = ".pdf,application/pdf";

    /// <summary>message shown when the file is bigger than <see cref="MaxSizeInBytes"/></summary>
    public const string TooBigMessage = "The PDF cannot be bigger than 10 MB.";

    /// <summary>message shown when the bytes are not a pdf, whatever the name of the file</summary>
    public const string NotAPdfMessage = "This file is not a PDF.";

    /// <summary>message of the server when the admin tries to remove the version shown to every language</summary>
    public const string MainVersionCannotBeRemovedMessage = "The main version cannot be removed, upload a new PDF to replace it.";

    // every pdf starts with %PDF-
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    /// <summary>true when the bytes start like a pdf, the name of the file proves nothing</summary>
    public static bool IsPdf(byte[]? content)
        => content is not null && content.Length >= PdfSignature.Length && content.AsSpan(0, PdfSignature.Length).SequenceEqual(PdfSignature);

    // name of the file without the folders a browser can add, the same rule as the entity
    private static string NameWithoutFolders(string? fileName)
        => (fileName ?? string.Empty).Replace('\\', '/').Split('/').Last().Trim();

    /// <summary>
    /// a pdf picked by the admin, it replaces the current version of the same text and language
    /// </summary>
    public class Upload
    {
        /// <summary>which legal text the pdf is</summary>
        public LegalDocumentKind Kind { get; set; }

        /// <summary>two letter code of the translation, null for the main version shown to every language</summary>
        public string? Language { get; set; }

        /// <summary>name of the file, eg privacy.pdf</summary>
        public string FileName { get; set; } = string.Empty;

        /// <summary>the bytes of the file, sent as base64 in the json</summary>
        // ! never logged, the request logger would write the whole pdf in the logs
        [NotLogged]
        public byte[] Content { get; set; } = [];

        /// <summary>
        /// checked on the client before the upload, then again on the server
        /// </summary>
        public class Validator : AbstractValidator<Upload>
        {
            /// <summary>
            /// a known text and language, a name and the bytes of a pdf under the limit
            /// </summary>
            public Validator()
            {
                RuleFor(x => x.Kind)
                    .IsInEnum()
                    .WithMessage("Choose the privacy statement or the general terms.");

                RuleFor(x => x.Language)
                    .Must(language => language is null || Languages.IsSupported(language))
                    .WithMessage("This language is not offered on the site.");

                // ! only the name after the last folder is kept, so C:\fakepath\ is a file without name
                RuleFor(x => x.FileName)
                    .Must(name => !string.IsNullOrWhiteSpace(NameWithoutFolders(name)))
                    .WithMessage("The file has no name.")
                    .MaximumLength(FileNameMaxLength)
                    .WithMessage($"The file name cannot exceed {FileNameMaxLength} characters.");

                RuleFor(x => x.Content)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty()
                    .WithMessage("Choose a PDF to upload.")
                    .Must(content => content.Length <= MaxSizeInBytes)
                    .WithMessage(TooBigMessage)
                    .Must(IsPdf)
                    .WithMessage(NotAPdfMessage);
            }
        }
    }
}
