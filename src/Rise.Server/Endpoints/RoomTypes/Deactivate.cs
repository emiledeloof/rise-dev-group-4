using Rise.Shared.Identity;
using Rise.Shared.RoomTypes;

namespace Rise.Server.Endpoints.RoomTypes;

/// <summary>
/// closes a room type for sale, its rooms are hidden from the guests, admin only
/// </summary>
public class Deactivate(IRoomTypeService roomTypeService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/room-types/{roomTypeId:int}/deactivate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => roomTypeService.DeactivateAsync(Route<int>("roomTypeId"), ct);
}
