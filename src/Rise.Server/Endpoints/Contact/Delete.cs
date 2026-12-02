using Rise.Shared.Contact;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Contact;

/// <summary>
/// Admin endpoint that deletes a guest contact request.
/// </summary>
public class Delete(IContactAdminService contactAdminService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Verbs(Http.DELETE);
        Routes("/api/contact-requests/{contactRequestId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => contactAdminService.DeleteAsync(Route<int>("contactRequestId"), ct);
}
