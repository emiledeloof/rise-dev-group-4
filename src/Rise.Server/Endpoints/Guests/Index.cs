using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// a page of the previous and current guests, admin only
/// </summary>
public class Index(IGuestService guestService) : Endpoint<GuestRequest.Index, Result<GuestResponse.Index>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/guests");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the search and the page to the service
    /// </summary>
    public override Task<Result<GuestResponse.Index>> ExecuteAsync(GuestRequest.Index req, CancellationToken ct)
        => guestService.GetIndexAsync(req, ct);
}
