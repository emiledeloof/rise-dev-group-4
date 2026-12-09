namespace Rise.Domain.Rooms;

/// <summary>
/// a kind of room the estate sells, for example deluxe room, several rooms can share the same type
/// </summary>
public class RoomType : Entity
{
    private string _name = string.Empty;

    /// <summary>
    /// name shown to the admin and later to the guest, for example deluxe room
    /// </summary>
    public string Name
    {
        get => _name;
        set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    private string? _description;

    /// <summary>
    /// what the type offers, null when the admin wrote nothing
    /// </summary>
    public string? Description
    {
        get => _description;
        set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>most rooms of the estate sleep two, used when the admin gives no capacity</summary>
    public const int DefaultMaxGuests = 2;

    private int _maxGuests = DefaultMaxGuests;

    /// <summary>how many guests can sleep in one room of this type</summary>
    public int MaxGuests
    {
        get => _maxGuests;
        set => _maxGuests = Guard.Against.NegativeOrZero(value);
    }

    private int? _sizeInSquareMeters;

    /// <summary>floor area of one room of this type, null when unknown</summary>
    public int? SizeInSquareMeters
    {
        get => _sizeInSquareMeters;
        set => _sizeInSquareMeters = value is null ? null : Guard.Against.NegativeOrZero(value.Value);
    }

    private string? _view;

    /// <summary>for example garden view, null when unknown</summary>
    public string? View
    {
        get => _view;
        set => _view = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private string? _policies;

    /// <summary>free text with the occupancy, pet and cot rules, null when the hotel wrote none</summary>
    public string? Policies
    {
        get => _policies;
        set => _policies = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// an inactive type is closed for sale, its rooms are hidden from the guests but stay in the admin pages
    /// </summary>
    public bool IsActive { get; private set; } = true;

    private readonly List<RoomTypePhoto> _photos = [];

    /// <summary>photos in display order, the first one is the photo of the room card</summary>
    public IReadOnlyList<RoomTypePhoto> Photos => _photos.AsReadOnly();

    private readonly List<Rate> _rates = [];

    /// <summary>prices of the type, shared by all its rooms, periods can overlap</summary>
    public IReadOnlyList<Rate> Rates => _rates.AsReadOnly();

    private readonly List<Amenity> _amenities = [];

    /// <summary>
    /// what the type offers, also the inactive amenities, the guest only sees the active ones
    /// </summary>
    public IReadOnlyList<Amenity> Amenities => _amenities.AsReadOnly();

    private readonly List<RoomTypeTranslation> _translations = [];

    /// <summary>
    /// texts per language, a language without row shows the english texts and has no bed configuration
    /// </summary>
    public IReadOnlyList<RoomTypeTranslation> Translations => _translations.AsReadOnly();

    /// <summary>
    /// entity framework core constructor
    /// </summary>
    private RoomType()
    {
    }

    /// <summary>
    /// creates a room type with a name and an optional description
    /// </summary>
    public RoomType(string name, string? description = null, int maxGuests = DefaultMaxGuests)
    {
        Name = name;
        Description = description;
        MaxGuests = maxGuests;
    }

    /// <summary>
    /// opens the type for sale again, its rooms come back in the search of the guests
    /// </summary>
    public void Activate() => IsActive = true;

    /// <summary>
    /// closes the type for sale, the existing bookings of its rooms are kept
    /// </summary>
    public void Deactivate() => IsActive = false;

    /// <summary>adds a price to the type, every room of the type can be booked with it</summary>
    public Rate AddRate(string name, decimal pricePerNight, string? description = null, DateOnly? validFrom = null, DateOnly? validTo = null)
    {
        var rate = new Rate(this, name, pricePerNight, description, validFrom, validTo);
        _rates.Add(rate);
        return rate;
    }

    /// <summary>adds a photo at the end, so it is shown after the others</summary>
    public RoomTypePhoto AddPhoto(string url)
    {
        var photo = new RoomTypePhoto(this, url) { Position = _photos.Count };
        _photos.Add(photo);
        return photo;
    }

    /// <summary>the type shows exactly these photos afterwards, in the order of the list</summary>
    public void ReplacePhotos(IEnumerable<string> urls)
    {
        // ! trimmed and without duplicates, the same image twice in the carousel makes no sense
        var wanted = Guard.Against.Null(urls)
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => url.Trim())
            .Distinct()
            .ToList();

        // * a soft deleted photo is dropped too, so the same url comes back as a new photo
        _photos.RemoveAll(photo => photo.IsDeleted || !wanted.Contains(photo.Url));

        // ! a kept photo stays the same object, so the database updates its row instead of creating a new one
        for (var position = 0; position < wanted.Count; position++)
        {
            var url = wanted[position];
            var photo = _photos.FirstOrDefault(p => p.Url == url) ?? AddPhoto(url);
            photo.Position = position;
        }

        _photos.Sort((a, b) => a.Position.CompareTo(b.Position));
    }

    /// <summary>
    /// links an amenity to the type, adding the same amenity twice does nothing
    /// </summary>
    public void AddAmenity(Amenity amenity)
    {
        Guard.Against.Null(amenity);

        if (!_amenities.Contains(amenity))
            _amenities.Add(amenity);
    }

    /// <summary>
    /// the type offers exactly these amenities afterwards, duplicates are ignored
    /// </summary>
    public void ReplaceAmenities(IEnumerable<Amenity> amenities)
    {
        var wanted = Guard.Against.Null(amenities).ToList();

        _amenities.RemoveAll(a => !wanted.Contains(a));
        foreach (var amenity in wanted)
            AddAmenity(amenity);
    }

    /// <summary>
    /// sets the beds in one language, an empty text removes it
    /// </summary>
    public void SetBedConfiguration(string language, string? bedConfiguration)
        => Translate(language, t => t.BedConfiguration = Clean(bedConfiguration));

    /// <summary>
    /// sets the name, description, view and policies in one language, an empty text shows the english one to the guest
    /// </summary>
    public void SetTexts(string language, string? name, string? description, string? view, string? policies)
        => Translate(language, t =>
        {
            t.Name = Clean(name);
            t.Description = Clean(description);
            t.View = Clean(view);
            t.Policies = Clean(policies);
        });

    /// <summary>
    /// changes the row of the language, a row without any text left is removed
    /// </summary>
    private void Translate(string language, Action<RoomTypeTranslation> change)
    {
        var code = Language.EnsureSupported(language);
        var translation = _translations.SingleOrDefault(t => t.Language == code);
        if (translation is null)
        {
            translation = new RoomTypeTranslation(code);
            _translations.Add(translation);
        }

        change(translation);

        if (translation.IsEmpty)
            _translations.Remove(translation);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// name in the asked language, the english <see cref="Name"/> when it has no translation
    /// </summary>
    public string NameIn(string language)
    {
        var code = language?.Trim().ToLowerInvariant();
        return _translations.FirstOrDefault(t => t.Language == code)?.Name ?? Name;
    }

    /// <summary>
    /// beds in the asked language, the default language when it has no translation, null when the type has none
    /// </summary>
    public string? BedConfigurationIn(string language)
    {
        var code = language?.Trim().ToLowerInvariant();
        return _translations.FirstOrDefault(t => t.Language == code)?.BedConfiguration
            ?? _translations.FirstOrDefault(t => t.Language == Language.Default)?.BedConfiguration;
    }
}
