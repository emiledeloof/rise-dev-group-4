using Rise.Shared.Contact;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Contact;

/// <summary>
/// Admin endpoint marking a guest contact request as read.
/// </summary>
public class MarkAsRead(IContactAdminService contactAdminService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Put("/api/contact-requests/{contactRequestId:int}/read");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => contactAdminService.MarkAsReadAsync(Route<int>("contactRequestId"), ct);
}
