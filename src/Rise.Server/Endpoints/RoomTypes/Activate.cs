using Rise.Shared.Identity;
using Rise.Shared.RoomTypes;

namespace Rise.Server.Endpoints.RoomTypes;

/// <summary>
/// opens a room type for sale, its rooms come back in the search, admin only
/// </summary>
public class Activate(IRoomTypeService roomTypeService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/room-types/{roomTypeId:int}/activate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => roomTypeService.ActivateAsync(Route<int>("roomTypeId"), ct);
}
