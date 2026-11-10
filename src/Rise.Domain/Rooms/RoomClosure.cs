namespace Rise.Domain.Rooms;

/// <summary>
/// Blocks a room from being booked in a specific date range.
/// Created via Room.AddClosure().
/// </summary>
public class RoomClosure : Entity
{
    public Room Room { get; private set; } = default!;

    /// <summary>First day the room is closed (inclusive).</summary>
    public DateOnly From { get; set; }

    /// <summary>Last day the room is closed (inclusive).</summary>
    public DateOnly To { get; set; }

    public string? Reason { get; set; }

    /// <summary>When false the room is available again without deleting the record.</summary>
    public bool IsActive { get; set; } = true;

    private RoomClosure() { }

    internal RoomClosure(Room room, DateOnly from, DateOnly to, string? reason = null)
    {
        Room = Guard.Against.Null(room);
        From = Guard.Against.Default(from);
        To = Guard.Against.Default(to);
        if (to < from) throw new ArgumentException("To must be >= From.");
        Reason = reason;
    }
}
