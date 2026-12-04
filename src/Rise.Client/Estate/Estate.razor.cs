using Rise.Client.Common;

namespace Rise.Client.Estate;

/// <summary>
/// the estate and its surroundings, the texts and photos come from the content manager in the language of the guest
/// </summary>
public partial class Estate : ContentPageBase
{
    protected override string ContentPage => "estate";

    private const string DefaultHeroPhoto = "images/home/hero-1-house.jpg";

    // the name of the estate, the same in every language
    private const string DefaultHeroEyebrow = "Stazzu La Vigna di Maria";

    // shown until the content answers and when it cannot be loaded, the same as the defaults of the content manager
    private static readonly string[] DefaultGalleryPhotos =
    [
        "images/home/estate.jpg",
        "images/home/estate-2.jpg",
        "images/home/estate-3.jpg",
        "images/home/estate-4.jpg",
        "images/home/estate-5.jpg",
    ];

    // field of the content manager, eg highlights.1, its AppText keys are shown until the content answers
    private record EstateItem(string Icon, string Field, string TitleKey, string DescriptionKey);

    private static readonly EstateItem[] Highlights =
    [
        new("fa-seedling", "highlights.1", "EstateVineyardsTitle", "EstateVineyardsText"),
        new("fa-leaf", "highlights.2", "EstateGardensTitle", "EstateGardensText"),
        new("fa-mountain", "highlights.3", "EstateWoodlandTitle", "EstateWoodlandText"),
        new("fa-bed", "highlights.4", "EstateComfortTitle", "EstateComfortText"),
    ];

    private static readonly EstateItem[] Places =
    [
        new("fa-landmark", "places.1", "EstateOldTownTitle", "EstateOldTownText"),
        new("fa-water", "places.2", "EstateFonteNuovaTitle", "EstateFonteNuovaText"),
        new("fa-landmark-dome", "places.3", "EstateHistoryTitle", "EstateHistoryText"),
        new("fa-train", "places.4", "EstateTreninoTitle", "EstateTreninoText"),
    ];

    private string[] GalleryPhotos => DefaultGalleryPhotos
        .Select((fallback, i) => Value($"gallery.image.{i + 1}", fallback))
        .ToArray();
}
