namespace Rise.Shared.Settings;

/// <summary>
/// Public site settings displayed across the guest interface (such as the CIN).
/// </summary>
public class SiteSettingsDto
{
    public string Cin { get; set; } = string.Empty;
    public string? ContactEmail { get; set; }
}
