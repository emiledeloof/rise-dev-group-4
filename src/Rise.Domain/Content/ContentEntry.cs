using Ardalis.GuardClauses;
using Rise.Domain.Common;

namespace Rise.Domain.Content;

/// <summary>
/// Editable text or image reference for a specific page slot and language.
/// </summary>
public class ContentEntry : Entity
{
    public const int PageKeyMaxLength = 50;
    public const int FieldKeyMaxLength = 100;
    public const int LanguageMaxLength = 10;

    public string PageKey { get; private set; } = default!;
    public string FieldKey { get; private set; } = default!;
    public string Language { get; private set; } = default!;
    public ContentType Type { get; private set; }
    public string Value { get; private set; } = string.Empty;

    private ContentEntry() { }

    public ContentEntry(string pageKey, string fieldKey, string language, ContentType type, string value)
    {
        PageKey = NormalizeKey(pageKey, nameof(pageKey), PageKeyMaxLength);
        FieldKey = NormalizeKey(fieldKey, nameof(fieldKey), FieldKeyMaxLength);
        Language = Common.Language.EnsureSupported(language);
        Type = type;
        UpdateValue(value);
    }

    public void UpdateValue(string value)
    {
        Guard.Against.Null(value, nameof(value));
        Value = value.Trim();
    }

    private static string NormalizeKey(string key, string paramName, int maxLength)
    {
        Guard.Against.NullOrWhiteSpace(key, paramName);
        var normalized = key.Trim().ToLowerInvariant();
        if (normalized.Length > maxLength)
            throw new ArgumentException($"The {paramName} cannot exceed {maxLength} characters.", paramName);
        return normalized;
    }
}
