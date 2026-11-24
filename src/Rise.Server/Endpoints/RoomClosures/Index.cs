using Ardalis.Result;
using FastEndpoints;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;

namespace Rise.Server.Endpoints.RoomClosures;

public class Index(IRoomClosureService roomClosureService) : EndpointWithoutRequest<Result<IReadOnlyList<RoomClosureDto.Index>>>
{
    public override void Configure()
    {
        Get("/api/room-closures");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<IReadOnlyList<RoomClosureDto.Index>>> ExecuteAsync(CancellationToken ct)
        => roomClosureService.GetIndexAsync(ct);
}
