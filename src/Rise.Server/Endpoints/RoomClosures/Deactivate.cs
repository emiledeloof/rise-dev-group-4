using Ardalis.Result;
using FastEndpoints;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;

namespace Rise.Server.Endpoints.RoomClosures;

public class Deactivate(IRoomClosureService roomClosureService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Put("/api/room-closures/{id:int}/deactivate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => roomClosureService.DeactivateAsync(Route<int>("id"), ct);
}
