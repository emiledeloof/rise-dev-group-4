namespace Rise.Shared.Email;

public class EmailTemplateDto
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// language of the subject and body that were asked for
    /// </summary>
    public string Language { get; set; } = Common.Languages.Default;

    /// <summary>
    /// true when the asked language has no version yet, subject and body are then the English ones
    /// </summary>
    public bool IsFallback { get; set; }

    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<EmailPlaceholderDto> Placeholders { get; set; } = [];
}

public class EmailTemplateSummaryDto
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
}

/// <summary>
/// Values the test email dialog starts with.
/// </summary>
public class EmailTemplateTestDefaultsDto
{
    /// <summary>
    /// Number of the first booking, null when there are no bookings.
    /// </summary>
    public string? BookingNumber { get; set; }
}

public class EmailPlaceholderDto
{
    public string Tag { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
}
