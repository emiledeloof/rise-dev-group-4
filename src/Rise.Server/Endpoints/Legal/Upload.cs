using Rise.Shared.Identity;
using Rise.Shared.Legal;

namespace Rise.Server.Endpoints.Legal;

/// <summary>
/// stores a pdf picked by the admin as the new version of a legal text, admin only
/// </summary>
public class Upload(ILegalDocumentService legalDocumentService) : Endpoint<LegalDocumentRequest.Upload, Result<LegalDocumentResponse.Upload>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/legal-documents");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// only called with a valid body, the validator already refused a file that is not a pdf
    /// </summary>
    public override Task<Result<LegalDocumentResponse.Upload>> ExecuteAsync(LegalDocumentRequest.Upload req, CancellationToken ct)
        => legalDocumentService.UploadAsync(req, ct);
}
