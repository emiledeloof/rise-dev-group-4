namespace Rise.Domain.ExtraServices;

/// <summary>
/// name and description of an <see cref="ExtraService"/> in one language, owned by the extra, created via <see cref="ExtraService.SetTranslation"/>
/// a missing text shows the english one of the extra to the guest
/// </summary>
public class ExtraServiceTranslation
{
    /// <summary>
    /// two letter code, one of <see cref="Language.Supported"/>
    /// </summary>
    public string Language { get; private set; } = string.Empty;

    /// <summary>name in this language, eg Ontbijt</summary>
    public string? Name { get; internal set; }

    /// <summary>description in this language</summary>
    public string? Description { get; internal set; }

    /// <summary>
    /// entity framework core constructor
    /// </summary>
    private ExtraServiceTranslation()
    {
    }

    internal ExtraServiceTranslation(string language, string? name, string? description)
    {
        Language = Common.Language.EnsureSupported(language);
        Name = name;
        Description = description;
    }
}
