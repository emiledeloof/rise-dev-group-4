namespace Rise.Domain.Settings;

/// <summary>
/// A VAT pct the admin allows on the bills, eg the Italian 22% standard rate.
/// The global setting, the extra services and the free bill lines pick one of these.
/// The bill lines and booked rooms copy the pct, so a change here never alters an existing bill.
/// </summary>
public class VatRate : Entity
{
    private string _name = string.Empty;

    /// <summary>
    /// Label shown next to the pct, eg "Aliquota ordinaria".
    /// </summary>
    public string Name
    {
        get => _name;
        private set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    private decimal _percentage;

    /// <summary>
    /// VAT pct, between 0 and 100.
    /// </summary>
    public decimal Percentage
    {
        get => _percentage;
        private set => _percentage = Guard.Against.OutOfRange(value, nameof(Percentage), 0m, 100m);
    }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private VatRate()
    {
    }

    public VatRate(string name, decimal percentage)
    {
        Update(name, percentage);
    }

    public void Update(string name, decimal percentage)
    {
        Name = name;
        Percentage = percentage;
    }
}
