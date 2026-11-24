namespace Rise.Domain.Rooms;

/// <summary>
/// A room in the hotel that can be booked by a guest.
/// </summary>
public class Room : Entity
{
    private string _roomNumber = string.Empty;
    public string RoomNumber
    {
        get => _roomNumber;
        set => _roomNumber = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    /// <summary>
    /// type of the room, several rooms can share the same type, for example two deluxe rooms 104 and 105
    /// </summary>
    // * what the guest sees and the rates live on the type, the room only adds its number
    public RoomType RoomType { get; private set; } = default!;

    private readonly List<RoomClosure> _closures = [];
    public IReadOnlyList<RoomClosure> Closures => _closures.AsReadOnly();

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Room()
    {
    }

    public Room(string roomNumber, RoomType roomType)
    {
        RoomNumber = roomNumber;
        // ! a new room always has a type
        RoomType = Guard.Against.Null(roomType);
    }

    /// <summary>
    /// links the room to a type, a room has one type at a time
    /// </summary>
    public void ChangeType(RoomType roomType)
    {
        RoomType = Guard.Against.Null(roomType);
    }

    public RoomClosure AddClosure(DateOnly from, DateOnly to, string? reason = null)
    {
        var closure = new RoomClosure(this, from, to, reason);
        _closures.Add(closure);
        return closure;
    }
}
