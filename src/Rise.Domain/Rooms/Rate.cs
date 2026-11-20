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
    /// refundable by default, the standard policy of the client
    /// </summary>
    public CancellationPolicy CancellationPolicy { get; set; } = CancellationPolicy.Refundable;

    /// <summary>
    /// 100 pct refund when cancelled at least this nb of days before arrival, only for a refundable rate
    /// </summary>
    private int _fullRefundDays = 30;
    public int FullRefundDays
    {
        get => _fullRefundDays;
        set => _fullRefundDays = Guard.Against.Negative(value);
    }

    /// <summary>
    /// partial refund when cancelled at least this nb of days before arrival, nothing after
    /// </summary>
    private int _partialRefundDays = 7;
    public int PartialRefundDays
    {
        get => _partialRefundDays;
        set => _partialRefundDays = Guard.Against.Negative(value);
    }

    /// <summary>
    /// pct refunded in the partial period, between 0 and 100
    /// </summary>
    private int _partialRefundPercent = 50;
    public int PartialRefundPercent
    {
        get => _partialRefundPercent;
        set => _partialRefundPercent = Guard.Against.OutOfRange(value, nameof(value), 0, 100);
    }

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
