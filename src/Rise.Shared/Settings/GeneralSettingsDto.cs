namespace Rise.Shared.Settings;

public class GeneralSettingsDto
{
    public required bool IsVatEnabled { get; set; }
    public required decimal VatPercentage { get; set; }
    public int MaxBookingNights { get; set; } = 30;
    public int BookingWindowMonths { get; set; } = 12;
}
