using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// erases the personal data of a guest for good (GDPR art. 17), admins only
/// 404 for an unknown or already erased guest, 409 while the guest has a stay now or later
/// </summary>
public sealed class DeletePersonalData(IGuestService guestService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Delete("/api/guests/{guestId}/personal-data");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => guestService.DeletePersonalDataAsync(Route<int>("guestId"), ct);
}
