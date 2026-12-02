using Rise.Shared.Contact;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Contact;

/// <summary>
/// Admin endpoint returning all active guest contact requests, newest first.
/// </summary>
public class Index(IContactAdminService contactAdminService)
    : EndpointWithoutRequest<Result<ContactAdminResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/contact-requests");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<ContactAdminResponse.Index>> ExecuteAsync(CancellationToken ct)
        => contactAdminService.GetIndexAsync(ct);
}
