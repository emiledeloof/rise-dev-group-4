namespace Rise.Domain.Rooms;

/// <summary>a photo of a room type, shared by all the rooms of the type, created with RoomType.AddPhoto</summary>
public class RoomTypePhoto : Entity
{
    /// <summary>type the photo belongs to</summary>
    public RoomType RoomType { get; private set; } = default!;

    private string _url = string.Empty;

    /// <summary>path of the image, for example images/rooms/deluxe-room-1.jpg</summary>
    public string Url
    {
        get => _url;
        set => _url = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    /// <summary>entity framework core constructor</summary>
    private RoomTypePhoto()
    {
    }

    internal RoomTypePhoto(RoomType roomType, string url)
    {
        RoomType = Guard.Against.Null(roomType);
        Url = url;
    }
}
