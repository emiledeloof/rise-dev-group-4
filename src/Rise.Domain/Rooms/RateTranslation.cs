namespace Rise.Domain.Rooms;

/// <summary>
/// name and conditions of a <see cref="Rate"/> in one language, owned by the rate, created via <see cref="Rate.SetTranslation"/>
/// a missing text shows the english one of the rate to the guest
/// </summary>
public class RateTranslation
{
    /// <summary>
    /// two letter code, one of <see cref="Language.Supported"/>
    /// </summary>
    public string Language { get; private set; } = string.Empty;

    /// <summary>name in this language, eg Niet-terugbetaalbaar</summary>
    public string? Name { get; internal set; }

    /// <summary>conditions in this language</summary>
    public string? Description { get; internal set; }

    /// <summary>
    /// entity framework core constructor
    /// </summary>
    private RateTranslation()
    {
    }

    internal RateTranslation(string language, string? name, string? description)
    {
        Language = Common.Language.EnsureSupported(language);
        Name = name;
        Description = description;
    }
}
