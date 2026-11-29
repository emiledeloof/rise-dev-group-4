namespace Rise.Domain.Settings;

public class GeneralSettings : Entity
{
    public const int SingletonId = 1;
    public const int DefaultMaxBookingNights = 30;
    public const int MinBookingNightsLimit = 1;
    public const int MaxBookingNightsLimit = 365;

    public bool IsVatEnabled { get; private set; }
    public decimal VatPercentage { get; private set; }

    /// <summary>
    /// longest stay a guest can book on the website, manual bookings of an admin are not limited
    /// </summary>
    public int MaxBookingNights { get; private set; } = DefaultMaxBookingNights;

    private GeneralSettings()
    {
    }

    public GeneralSettings(bool isVatEnabled, decimal vatPercentage, int maxBookingNights = DefaultMaxBookingNights)
    {
        Id = SingletonId;
        Update(isVatEnabled, vatPercentage);
        ChangeMaxBookingNights(maxBookingNights);
    }

    public void Update(bool isVatEnabled, decimal vatPercentage)
    {
        IsVatEnabled = isVatEnabled;
        VatPercentage = Guard.Against.OutOfRange(vatPercentage, nameof(vatPercentage), 0m, 100m);
    }

    public void ChangeMaxBookingNights(int maxBookingNights)
    {
        MaxBookingNights = Guard.Against.OutOfRange(maxBookingNights, nameof(maxBookingNights), MinBookingNightsLimit, MaxBookingNightsLimit);
    }
}
