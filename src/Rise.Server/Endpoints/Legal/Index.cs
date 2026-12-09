using Rise.Shared.Legal;

namespace Rise.Server.Endpoints.Legal;

/// <summary>
/// every live legal pdf without its bytes, public: the privacy and terms pages pick the one of the guest
/// </summary>
public class Index(ILegalDocumentService legalDocumentService) : EndpointWithoutRequest<Result<LegalDocumentResponse.Index>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/legal-documents");
        AllowAnonymous();
    }

    /// <summary>
    /// asks the service for the list
    /// </summary>
    public override Task<Result<LegalDocumentResponse.Index>> ExecuteAsync(CancellationToken ct)
        => legalDocumentService.GetIndexAsync(ct);
}
