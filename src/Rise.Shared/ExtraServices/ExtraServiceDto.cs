using Rise.Shared.Common;

namespace Rise.Shared.ExtraServices;

/// <summary>
/// Extra service data shared between client and server.
/// </summary>
public static class ExtraServiceDto
{
    /// <summary>
    /// Service item displayed in admin and selection lists.
    /// </summary>
    public class Index
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        public string? Description { get; set; }
        public required decimal Price { get; set; }
        public required ChargeCadence Cadence { get; set; }
        public required bool IsPerPerson { get; set; }
        public decimal VatPercentage { get; set; }
        public required bool IsActive { get; set; }

        /// <summary>
        /// name and description per language code other than english, only filled for the admin page
        /// </summary>
        public IReadOnlyDictionary<string, Texts> Translations { get; set; } = new Dictionary<string, Texts>();
    }

    /// <summary>
    /// name and description of an extra in one language, an empty text shows the english one
    /// </summary>
    public class Texts
    {
        public string? Name { get; set; }
        public string? Description { get; set; }

        /// <summary>
        /// true when every translation fits the extra columns, name 100 and description 1000 characters
        /// </summary>
        public static bool AllFit(IReadOnlyDictionary<string, Texts>? translations)
            => translations is null || translations.All(t =>
                Languages.IsSupported(t.Key) && t.Key != Languages.Default
                && (t.Value.Name?.Trim().Length ?? 0) <= 100
                && (t.Value.Description?.Trim().Length ?? 0) <= 1000);
    }
}
