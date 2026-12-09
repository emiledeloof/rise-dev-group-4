namespace Rise.Shared.Legal;

/// <summary>
/// legal documents as the admin list and the public pages see them
/// </summary>
public static class LegalDocumentDto
{
    /// <summary>
    /// one pdf, without its bytes, the browser loads them from <see cref="Url"/>
    /// </summary>
    public class Version
    {
        /// <summary>id of the pdf, a new upload gets a new id</summary>
        public required int Id { get; set; }

        /// <summary>which legal text the pdf is</summary>
        public required LegalDocumentKind Kind { get; set; }

        /// <summary>two letter code of the translation, null for the main version</summary>
        public string? Language { get; set; }

        /// <summary>name of the uploaded file, eg privacy.pdf</summary>
        public required string FileName { get; set; }

        /// <summary>size of the file</summary>
        public required int SizeInBytes { get; set; }

        /// <summary>moment of the upload, utc</summary>
        public required DateTime UploadedAt { get; set; }

        /// <summary>relative url of the pdf, see <see cref="LegalDocumentUrls"/></summary>
        public required string Url { get; set; }

        /// <summary>true for the version shown when the language of the guest has no translation</summary>
        public bool IsMainVersion => Language is null;
    }

    /// <summary>
    /// the pdf a guest reading in that language sees: the translation, else the main version, else none
    /// </summary>
    public static Version? Pick(IEnumerable<Version> versions, LegalDocumentKind kind, string language)
    {
        var ofKind = versions.Where(v => v.Kind == kind).ToList();
        return ofKind.FirstOrDefault(v => v.Language == language) ?? ofKind.FirstOrDefault(v => v.IsMainVersion);
    }
}
