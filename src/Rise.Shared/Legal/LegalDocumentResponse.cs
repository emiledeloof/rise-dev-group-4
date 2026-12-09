namespace Rise.Shared.Legal;

/// <summary>
/// answers of the legal document endpoints
/// </summary>
public static class LegalDocumentResponse
{
    /// <summary>
    /// every live pdf, main versions first, then the translations in the order of the languages
    /// </summary>
    public class Index
    {
        /// <summary>the pdfs, without their bytes</summary>
        public List<LegalDocumentDto.Version> Versions { get; set; } = [];
    }

    /// <summary>
    /// the pdf just stored
    /// </summary>
    public class Upload
    {
        /// <summary>the new version, it replaced the previous one of the same text and language</summary>
        public required LegalDocumentDto.Version Version { get; set; }
    }
}
