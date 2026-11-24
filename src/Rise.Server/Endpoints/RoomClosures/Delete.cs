using Ardalis.Result;
using FastEndpoints;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;

namespace Rise.Server.Endpoints.RoomClosures;

public class Delete(IRoomClosureService roomClosureService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Verbs(Http.DELETE);
        Routes("/api/room-closures/{id:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => roomClosureService.DeleteAsync(Route<int>("id"), ct);
}
