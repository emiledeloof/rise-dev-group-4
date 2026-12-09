namespace Rise.Domain.ExtraServices;

/// <summary>
/// An additional service offered by the hotel (e.g. Breakfast, Extra Cleaning, Bicycle Rental).
/// Can be charged per night or once, and per person or per booking.
/// </summary>
public class ExtraService : Entity
{
    private string _name = string.Empty;

    /// <summary>
    /// Display name of the extra service (e.g. "Breakfast").
    /// </summary>
    public string Name
    {
        get => _name;
        set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    private string? _description;

    /// <summary>
    /// Optional description of what the extra service provides.
    /// </summary>
    public string? Description
    {
        get => _description;
        set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private decimal _price;

    /// <summary>
    /// Base price in EUR (must not be negative).
    /// </summary>
    public decimal Price
    {
        get => _price;
        set => _price = Guard.Against.Negative(value);
    }

    /// <summary>
    /// Billing frequency (PerNight or Once).
    /// </summary>
    public ChargeCadence Cadence { get; set; } = ChargeCadence.PerNight;

    /// <summary>
    /// If true, the price is multiplied by the number of guests (e.g. Breakfast).
    /// If false, charged per booking / fixed unit (e.g. Extra Cleaning).
    /// </summary>
    public bool IsPerPerson { get; set; }

    /// <summary>
    /// Whether this extra service is currently active and available to offer.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Italian standard rate, used when no VAT pct is given.
    /// </summary>
    public const decimal DefaultVatPercentage = 22m;

    private decimal _vatPercentage = DefaultVatPercentage;

    /// <summary>
    /// VAT pct charged on this extra when VAT is enabled, one of the managed VAT rates.
    /// Each extra has its own, eg breakfast 10% and an excursion 22%.
    /// </summary>
    public decimal VatPercentage
    {
        get => _vatPercentage;
        set => _vatPercentage = Guard.Against.OutOfRange(value, nameof(VatPercentage), 0m, 100m);
    }

    /// <summary>
    /// Parameterless constructor for Entity Framework Core.
    /// </summary>
    private ExtraService()
    {
    }

    /// <summary>
    /// Creates a new extra service with required invariants.
    /// </summary>
    public ExtraService(
        string name,
        decimal price,
        ChargeCadence cadence = ChargeCadence.PerNight,
        bool isPerPerson = false,
        string? description = null,
        decimal vatPercentage = DefaultVatPercentage)
    {
        Name = name;
        Price = price;
        Cadence = cadence;
        IsPerPerson = isPerPerson;
        Description = description;
        VatPercentage = vatPercentage;
        IsActive = true;
    }

    /// <summary>
    /// Updates mutable fields of the extra service.
    /// </summary>
    public void Update(
        string name,
        decimal price,
        ChargeCadence cadence,
        bool isPerPerson,
        string? description,
        decimal vatPercentage)
    {
        Name = name;
        Price = price;
        Cadence = cadence;
        IsPerPerson = isPerPerson;
        Description = description;
        VatPercentage = vatPercentage;
    }

    private readonly List<ExtraServiceTranslation> _translations = [];

    /// <summary>
    /// name and description per language, a language without row shows the english ones
    /// </summary>
    public IReadOnlyList<ExtraServiceTranslation> Translations => _translations.AsReadOnly();

    /// <summary>
    /// sets the name and description in one language, empty texts remove the translation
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
            _translations.Add(new ExtraServiceTranslation(code, name, description));
        }
        else
        {
            existing.Name = name;
            existing.Description = description;
        }
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
