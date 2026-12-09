namespace Rise.Domain.Legal;

/// <summary>
/// one pdf of a legal text, either the main version for every language or the translation for one language
/// </summary>
// * a new pdf is a new row, the old one is deleted, so the url of a version always serves the same bytes
public class LegalDocument : Entity
{
    /// <summary>longest file name kept, longer names are refused</summary>
    public const int FileNameMaxLength = 255;

    /// <summary>biggest pdf accepted, 10 MB, same limit as the media library</summary>
    public const int MaxSizeInBytes = 10 * 1024 * 1024;

    /// <summary>every pdf starts with these bytes, %PDF-</summary>
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    private string _fileName = string.Empty;

    /// <summary>which legal text this pdf is</summary>
    public LegalDocumentKind Kind { get; private set; }

    /// <summary>
    /// two letter code of the translation, null for the main version shown when the language of the guest has none
    /// </summary>
    public string? Language { get; private set; }

    /// <summary>name of the file on the computer of the admin, without its folders, eg privacy.pdf</summary>
    public string FileName
    {
        get => _fileName;
        private set
        {
            Guard.Against.NullOrWhiteSpace(value);
            // ! a browser can send the full path, eg C:\fakepath\privacy.pdf, only the name is useful
            var name = value.Replace('\\', '/').Split('/').Last().Trim();
            Guard.Against.NullOrWhiteSpace(name, nameof(FileName));
            Guard.Against.StringTooLong(name, FileNameMaxLength, nameof(FileName));
            _fileName = name;
        }
    }

    /// <summary>the pdf itself</summary>
    public byte[] Content { get; private set; } = [];

    /// <summary>size of <see cref="Content"/>, kept apart so the list can show it without loading the pdf</summary>
    public int SizeInBytes { get; private set; }

    /// <summary>true for the main version, the one shown when the language of the guest has no translation</summary>
    public bool IsMainVersion => Language is null;

    /// <summary>entity framework core constructor</summary>
    private LegalDocument()
    {
    }

    /// <summary>
    /// a new pdf of a legal text, language null for the main version
    /// </summary>
    public LegalDocument(LegalDocumentKind kind, string? language, string fileName, byte[] content)
    {
        Guard.Against.EnumOutOfRange(kind);
        Kind = kind;
        Language = language is null ? null : Rise.Domain.Common.Language.EnsureSupported(language);
        FileName = fileName;

        Guard.Against.NullOrEmpty(content);
        Guard.Against.OutOfRange(content.Length, nameof(content), 1, MaxSizeInBytes);
        if (!IsPdf(content))
            throw new ArgumentException("Only pdf files can be stored as a legal document.", nameof(content));
        Content = content;
        SizeInBytes = content.Length;
    }

    /// <summary>true when the bytes start like a pdf, the name of the file proves nothing</summary>
    public static bool IsPdf(byte[] content)
        => content.Length >= PdfSignature.Length && content.AsSpan(0, PdfSignature.Length).SequenceEqual(PdfSignature);
}
