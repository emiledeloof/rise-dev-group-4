using Ardalis.GuardClauses;
using Rise.Domain.Common;

namespace Rise.Domain.Email;

/// <summary>
/// Represents an editable email template, such as the booking confirmation email.
/// Subject and body live per language in <see cref="Translations"/>, the default language is always there.
/// </summary>
public class EmailTemplate : Entity
{
    private readonly List<EmailTemplateTranslation> _translations = [];

    public string Key { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string Description { get; private set; } = default!;

    /// <summary>
    /// subject and body per language, the default language is always there
    /// </summary>
    public IReadOnlyList<EmailTemplateTranslation> Translations => _translations.AsReadOnly();

    private EmailTemplate() { }

    /// <summary>
    /// creates the template with its subject and body in the default language
    /// </summary>
    public EmailTemplate(string key, string name, string subject, string body, string description)
    {
        Key = Guard.Against.NullOrWhiteSpace(key, nameof(key));
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name));
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description));
        SetTranslation(Language.Default, subject, body);
    }

    /// <summary>
    /// sets the subject and body of one language, the other languages stay as they are
    /// </summary>
    public void SetTranslation(string language, string subject, string body)
    {
        var code = Language.EnsureSupported(language);
        var existing = _translations.SingleOrDefault(t => t.Language == code);

        if (existing is null)
            _translations.Add(new EmailTemplateTranslation(code, subject, body));
        else
            existing.Update(subject, body);
    }

    /// <summary>
    /// true when the language has its own subject and body
    /// </summary>
    public bool HasTranslation(string language)
        => _translations.Any(t => t.Language == language?.Trim().ToLowerInvariant());

    /// <summary>
    /// subject and body in the asked language, the default language when it has no translation
    /// </summary>
    public EmailTemplateTranslation TranslationIn(string language)
    {
        var code = language?.Trim().ToLowerInvariant();
        return _translations.FirstOrDefault(t => t.Language == code)
            ?? _translations.First(t => t.Language == Language.Default);
    }
}
