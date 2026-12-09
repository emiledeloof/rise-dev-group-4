using Rise.Shared.Identity;
using Rise.Shared.Legal;

namespace Rise.Server.Endpoints.Legal;

/// <summary>
/// removes the translation of a legal text, admin only
/// </summary>
public class Delete(ILegalDocumentService legalDocumentService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        // ? verbs and routes instead of the delete helper, the class has the same name
        Verbs(Http.DELETE);
        Routes("/api/legal-documents/{legalDocumentId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => legalDocumentService.DeleteAsync(Route<int>("legalDocumentId"), ct);
}
