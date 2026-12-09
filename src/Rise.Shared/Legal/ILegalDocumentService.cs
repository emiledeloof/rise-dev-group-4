namespace Rise.Shared.Legal;

/// <summary>
/// contract for the pdfs of the privacy statement and the general terms, the server implements it with the database, the client with http
/// </summary>
public interface ILegalDocumentService
{
    /// <summary>
    /// every live pdf without its bytes, public, the legal pages pick the one of the language of the guest
    /// </summary>
    Task<Result<LegalDocumentResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// stores the pdf and replaces the current version of the same text and language, invalid when it is not a pdf
    /// </summary>
    Task<Result<LegalDocumentResponse.Upload>> UploadAsync(LegalDocumentRequest.Upload request, CancellationToken ctx = default);

    /// <summary>
    /// removes a translation, not found for an unknown pdf, invalid for the main version
    /// </summary>
    Task<Result> DeleteAsync(int legalDocumentId, CancellationToken ctx = default);
}
