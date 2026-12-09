using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Legal;

namespace Rise.Client.Legal;

/// <summary>client side of ILegalDocumentService, calls the legal document endpoints over http</summary>
public class LegalDocumentService(HttpClient httpClient) : ILegalDocumentService
{
    private const string Url = "/api/legal-documents";

    /// <summary>get on the legal documents url, public, the privacy and terms pages call it too</summary>
    public async Task<Result<LegalDocumentResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<LegalDocumentResponse.Index>(response, ctx);
    }

    /// <summary>post with the pdf as base64 in the body</summary>
    public async Task<Result<LegalDocumentResponse.Upload>> UploadAsync(LegalDocumentRequest.Upload request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync<LegalDocumentResponse.Upload>(response, ctx);
    }

    /// <summary>delete on the url of the pdf</summary>
    public async Task<Result> DeleteAsync(int legalDocumentId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{legalDocumentId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
