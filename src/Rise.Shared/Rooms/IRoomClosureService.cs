using Ardalis.Result;

namespace Rise.Shared.Rooms;

public interface IRoomClosureService
{
    /// <summary>All non-deleted closures, newest first.</summary>
    Task<Result<IReadOnlyList<RoomClosureDto.Index>>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>Creates a closure; conflict when room has an overlapping active one.</summary>
    Task<Result<int>> CreateAsync(RoomClosureRequest.Create request, CancellationToken ctx = default);

    /// <summary>Soft-deletes the closure.</summary>
    Task<Result> DeleteAsync(int id, CancellationToken ctx = default);

    /// <summary>Makes the closure block bookings again.</summary>
    Task<Result> ActivateAsync(int id, CancellationToken ctx = default);

    /// <summary>Stops the closure from blocking bookings without removing it.</summary>
    Task<Result> DeactivateAsync(int id, CancellationToken ctx = default);
}
