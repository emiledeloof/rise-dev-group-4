namespace Rise.Domain.Rooms;

/// <summary>
/// refund rules of a refundable <see cref="Rate"/>, managed on the admin policies page and shared by many rates
/// eg Flexible: 100% back up to 30 days before arrival, 50% up to 7 days, nothing after
/// </summary>
public class RefundPolicy : Entity
{
    public const int NameMaxLength = 100;

    private string _name = string.Empty;

    /// <summary>name the admin picks the policy by, eg Flexible</summary>
    public string Name
    {
        get => _name;
        private set => _name = Guard.Against.StringTooLong(Guard.Against.NullOrWhiteSpace(value).Trim(), NameMaxLength);
    }

    /// <summary>100 pct refund when cancelled at least this nb of days before arrival</summary>
    public int FullRefundDays { get; private set; }

    /// <summary>partial refund when cancelled at least this nb of days before arrival, nothing after</summary>
    public int PartialRefundDays { get; private set; }

    /// <summary>pct refunded in the partial period, between 0 and 100</summary>
    public int PartialRefundPercent { get; private set; }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private RefundPolicy()
    {
    }

    public RefundPolicy(string name, int fullRefundDays, int partialRefundDays, int partialRefundPercent)
    {
        Update(name, fullRefundDays, partialRefundDays, partialRefundPercent);
    }

    /// <summary>
    /// changes the rules, every rate with this policy follows, existing bookings keep their own copy
    /// </summary>
    public void Update(string name, int fullRefundDays, int partialRefundDays, int partialRefundPercent)
    {
        Guard.Against.Negative(partialRefundDays);
        Guard.Against.OutOfRange(partialRefundPercent, nameof(partialRefundPercent), 0, 100);

        // ! eg 100 pct up to 30 days and 50 pct up to 40 days makes no sense for the guest
        if (fullRefundDays <= partialRefundDays)
            throw new ArgumentException("The full refund period must be longer than the partial one.", nameof(fullRefundDays));

        Name = name;
        FullRefundDays = fullRefundDays;
        PartialRefundDays = partialRefundDays;
        PartialRefundPercent = partialRefundPercent;
    }
}
