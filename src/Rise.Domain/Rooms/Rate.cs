using Rise.Domain.ExtraServices;

namespace Rise.Domain.Rooms;

/// <summary>
/// The price per night of a <see cref="RoomType"/> (e.g. Standard), created via <see cref="RoomType.AddRate"/>.
/// </summary>
public class Rate : Entity
{
    /// <summary>type the rate is sold for, every room of the type can be booked with it</summary>
    public RoomType RoomType { get; private set; } = default!;

    private readonly List<ExtraService> _includedServices = [];

    /// <summary>
    /// Extra services included in this rate package (e.g. Breakfast, Parking).
    /// </summary>
    public IReadOnlyCollection<ExtraService> IncludedServices => _includedServices.AsReadOnly();

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    private decimal _pricePerNight;
    public decimal PricePerNight
    {
        get => _pricePerNight;
        set => _pricePerNight = Guard.Against.NegativeOrZero(value);
    }

    public bool IsActive { get; set; } = true;

    // min nb of nights a guest must book with this rate, eg 1
    private int _minNights = 1;
    public int MinNights
    {
        get => _minNights;
        set => _minNights = Guard.Against.NegativeOrZero(value);
    }

    /// <summary>
    /// non refundable until the admin picks a <see cref="RefundPolicy"/>, see <see cref="MakeRefundable"/>
    /// </summary>
    public CancellationPolicy CancellationPolicy { get; private set; } = CancellationPolicy.NonRefundable;

    /// <summary>
    /// refund rules of a refundable rate, always null for a non refundable one
    /// </summary>
    public RefundPolicy? RefundPolicy { get; private set; }

    /// <summary>
    /// conditions of the rate shown to the guest, e.g. no refund after booking
    /// </summary>
    public string? Description { get; set; }

    // Either bound can be null for an open-ended availability period.
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Rate()
    {
    }

    internal Rate(RoomType roomType, string name, decimal pricePerNight, string? description = null, DateOnly? startDate = null, DateOnly? endDate = null)
    {
        RoomType = Guard.Against.Null(roomType);
        Name = name;
        PricePerNight = pricePerNight;
        Description = description;
        StartDate = startDate;
        EndDate = endDate;
    }

    /// <summary>
    /// the guest gets money back following the rules of the given policy
    /// </summary>
    public void MakeRefundable(RefundPolicy refundPolicy)
    {
        RefundPolicy = Guard.Against.Null(refundPolicy);
        CancellationPolicy = CancellationPolicy.Refundable;
    }

    /// <summary>
    /// the guest gets nothing back after booking
    /// </summary>
    public void MakeNonRefundable()
    {
        RefundPolicy = null;
        CancellationPolicy = CancellationPolicy.NonRefundable;
    }

    private readonly List<RateTranslation> _translations = [];

    /// <summary>
    /// name and conditions per language, a language without row shows the english ones
    /// </summary>
    public IReadOnlyList<RateTranslation> Translations => _translations.AsReadOnly();

    /// <summary>
    /// sets the name and conditions in one language, empty texts remove the translation
    /// </summary>
    public void SetTranslation(string language, string? name, string? description)
    {
        var code = Common.Language.EnsureSupported(language);
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        // ! the existing row is changed, not replaced, so entity framework updates it instead of deleting and inserting the same key
        var existing = _translations.SingleOrDefault(t => t.Language == code);
        if (name is null && description is null)
        {
            if (existing is not null)
                _translations.Remove(existing);
        }
        else if (existing is null)
        {
            _translations.Add(new RateTranslation(code, name, description));
        }
        else
        {
            existing.Name = name;
            existing.Description = description;
        }
    }

    /// <summary>
    /// removes the translations, eg when the english name follows a new policy and the old translations would lie
    /// </summary>
    public void ClearTranslations() => _translations.Clear();

    /// <summary>
    /// Associates an extra service as included in this rate package.
    /// </summary>
    public void AddIncludedService(ExtraService service)
    {
        Guard.Against.Null(service);
        if (!_includedServices.Any(s => ReferenceEquals(s, service) || (s.Id != 0 && s.Id == service.Id)))
        {
            _includedServices.Add(service);
        }
    }

    /// <summary>
    /// Removes an extra service from this rate package.
    /// </summary>
    public void RemoveIncludedService(ExtraService service)
    {
        Guard.Against.Null(service);
        _includedServices.RemoveAll(s => ReferenceEquals(s, service) || (s.Id != 0 && s.Id == service.Id));
    }

    /// <summary>
    /// Clears all included services from this rate package.
    /// </summary>
    public void ClearIncludedServices()
    {
        _includedServices.Clear();
    }

    /// <summary>
    /// Replaces the included extra services with the given collection.
    /// </summary>
    public void SetIncludedServices(IEnumerable<ExtraService> services)
    {
        Guard.Against.Null(services);
        _includedServices.Clear();
        foreach (var service in services)
        {
            AddIncludedService(service);
        }
    }
}
