namespace Rise.Domain.Rooms;

/// <summary>
/// texts of a <see cref="RoomType"/> in one language, owned by the room type
/// every text is optional, a missing one shows the english text of the type to the guest
/// </summary>
public class RoomTypeTranslation
{
    /// <summary>
    /// two letter code, one of <see cref="Language.Supported"/>
    /// </summary>
    public string Language { get; private set; } = string.Empty;

    /// <summary>beds of the room type in this language, eg 2 single beds</summary>
    public string? BedConfiguration { get; internal set; }

    /// <summary>name of the type in this language, the english one is <see cref="RoomType.Name"/></summary>
    public string? Name { get; internal set; }

    /// <summary>description in this language</summary>
    public string? Description { get; internal set; }

    /// <summary>view in this language, eg garden view</summary>
    public string? View { get; internal set; }

    /// <summary>occupancy, pet and cot rules in this language</summary>
    public string? Policies { get; internal set; }

    /// <summary>true when the row holds no text anymore, the room type then removes it</summary>
    internal bool IsEmpty => BedConfiguration is null && Name is null && Description is null && View is null && Policies is null;

    /// <summary>
    /// entity framework core constructor
    /// </summary>
    private RoomTypeTranslation()
    {
    }

    internal RoomTypeTranslation(string language)
    {
        Language = Common.Language.EnsureSupported(language);
    }
}
