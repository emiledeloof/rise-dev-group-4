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

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    /// <summary>
    /// type of the room, several rooms can share the same type, for example two deluxe rooms 104 and 105
    /// </summary>
    // * what the guest sees lives on the type, the room only adds its number
    public RoomType RoomType { get; private set; } = default!;

    /// <summary>
    /// A room can have multiple rates, including rates with overlapping availability periods.
    /// </summary>
    private readonly List<Rate> _rates = [];
    public IReadOnlyList<Rate> Rates => _rates.AsReadOnly();

    private readonly List<RoomClosure> _closures = [];
    public IReadOnlyList<RoomClosure> Closures => _closures.AsReadOnly();

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Room()
    {
    }

    public Room(string roomNumber, string name, RoomType roomType)
    {
        RoomNumber = roomNumber;
        Name = name;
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

    public Rate AddRate(string name, decimal pricePerNight, string? description = null, DateOnly? validFrom = null, DateOnly? validTo = null)
    {
        var rate = new Rate(this, name, pricePerNight, description, validFrom, validTo);
        _rates.Add(rate);
        return rate;
    }

    public RoomClosure AddClosure(DateOnly from, DateOnly to, string? reason = null)
    {
        var closure = new RoomClosure(this, from, to, reason);
        _closures.Add(closure);
        return closure;
    }
}
