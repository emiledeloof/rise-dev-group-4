using Ardalis.GuardClauses;

namespace Rise.Domain.Email;

/// <summary>
/// subject and body of an <see cref="EmailTemplate"/> in one language, owned by the template, created via <see cref="EmailTemplate.SetTranslation"/>
/// </summary>
public class EmailTemplateTranslation
{
    /// <summary>
    /// two letter code, one of <see cref="Common.Language.Supported"/>
    /// </summary>
    public string Language { get; private set; } = string.Empty;

    public string Subject { get; private set; } = string.Empty;

    /// <summary>
    /// full HTML document with placeholders like {GuestName}
    /// </summary>
    public string Body { get; private set; } = string.Empty;

    /// <summary>
    /// entity framework core constructor
    /// </summary>
    private EmailTemplateTranslation()
    {
    }

    internal EmailTemplateTranslation(string language, string subject, string body)
    {
        Language = Common.Language.EnsureSupported(language);
        Update(subject, body);
    }

    internal void Update(string subject, string body)
    {
        Subject = Guard.Against.NullOrWhiteSpace(subject, nameof(subject));
        Body = Guard.Against.NullOrWhiteSpace(body, nameof(body));
    }
}
