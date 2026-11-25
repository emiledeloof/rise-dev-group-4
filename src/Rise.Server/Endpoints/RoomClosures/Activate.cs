using Ardalis.Result;
using FastEndpoints;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;

namespace Rise.Server.Endpoints.RoomClosures;

public class Activate(IRoomClosureService roomClosureService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Put("/api/room-closures/{id:int}/activate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => roomClosureService.ActivateAsync(Route<int>("id"), ct);
}
