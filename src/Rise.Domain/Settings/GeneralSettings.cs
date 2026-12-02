namespace Rise.Domain.Settings;

public class GeneralSettings : Entity
{
    public const int SingletonId = 1;
    public const string DefaultCin = "IT090036C2000U5607";
    public const int MaxCinLength = 50;
    public const int DefaultMaxBookingNights = 30;
    public const int MinBookingNightsLimit = 1;
    public const int MaxBookingNightsLimit = 365;
    public const int DefaultBookingWindowMonths = 12;
    public const int MinBookingWindowMonths = 1;
    public const int MaxBookingWindowMonths = 36;

    public bool IsVatEnabled { get; private set; }
    public decimal VatPercentage { get; private set; }
    public string Cin { get; private set; } = DefaultCin;

    /// <summary>
    /// longest stay a guest can book on the website, manual bookings of an admin are not limited
    /// </summary>
    public int MaxBookingNights { get; private set; } = DefaultMaxBookingNights;

    /// <summary>
    /// how many months ahead a guest can book on the website, counted from today to the check in
    /// manual bookings of an admin are not limited
    /// </summary>
    public int BookingWindowMonths { get; private set; } = DefaultBookingWindowMonths;

    private GeneralSettings()
    {
    }

    public GeneralSettings(
        bool isVatEnabled,
        decimal vatPercentage,
        int maxBookingNights = DefaultMaxBookingNights,
        int bookingWindowMonths = DefaultBookingWindowMonths)
    {
        Id = SingletonId;
        Update(isVatEnabled, vatPercentage);
        ChangeMaxBookingNights(maxBookingNights);
        ChangeBookingWindowMonths(bookingWindowMonths);
    }

    public void Update(bool isVatEnabled, decimal vatPercentage)
    {
        IsVatEnabled = isVatEnabled;
        VatPercentage = Guard.Against.OutOfRange(vatPercentage, nameof(vatPercentage), 0m, 100m);
    }

    /// <summary>
    /// Updates the accommodation's CIN code shown in the public footer.
    /// </summary>
    public void UpdateCin(string cin)
    {
        Guard.Against.NullOrWhiteSpace(cin, nameof(cin));
        var trimmed = cin.Trim();
        if (trimmed.Length > MaxCinLength)
            throw new ArgumentException($"CIN cannot exceed {MaxCinLength} characters.", nameof(cin));

        Cin = trimmed;
    }

    public void ChangeMaxBookingNights(int maxBookingNights)
    {
        MaxBookingNights = Guard.Against.OutOfRange(maxBookingNights, nameof(maxBookingNights), MinBookingNightsLimit, MaxBookingNightsLimit);
    }

    public void ChangeBookingWindowMonths(int bookingWindowMonths)
    {
        BookingWindowMonths = Guard.Against.OutOfRange(bookingWindowMonths, nameof(bookingWindowMonths), MinBookingWindowMonths, MaxBookingWindowMonths);
    }
}
