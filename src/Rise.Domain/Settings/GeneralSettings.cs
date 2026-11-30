namespace Rise.Domain.Settings;

public class GeneralSettings : Entity
{
    public const int SingletonId = 1;
    public const string DefaultCin = "IT090036C2000U5607";
    public const int MaxCinLength = 50;

    public bool IsVatEnabled { get; private set; }
    public decimal VatPercentage { get; private set; }
    public string Cin { get; private set; } = DefaultCin;

    private GeneralSettings()
    {
    }

    public GeneralSettings(bool isVatEnabled, decimal vatPercentage)
    {
        Id = SingletonId;
        Update(isVatEnabled, vatPercentage);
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
}
