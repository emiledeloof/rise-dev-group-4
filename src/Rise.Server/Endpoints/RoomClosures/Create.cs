using Ardalis.Result;
using FastEndpoints;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;

namespace Rise.Server.Endpoints.RoomClosures;

public class Create(IRoomClosureService roomClosureService) : Endpoint<RoomClosureRequest.Create, Result<int>>
{
    public override void Configure()
    {
        Post("/api/room-closures");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<int>> ExecuteAsync(RoomClosureRequest.Create req, CancellationToken ct)
        => roomClosureService.CreateAsync(req, ct);
}
