using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Content;

namespace Rise.Client.Estate;

/// <summary>
/// the estate and its surroundings, the texts and photos come from the content manager in the language of the guest
/// </summary>
public partial class Estate : LocalizedComponentBase, IDisposable
{
    // key of the page in the content manager
    private const string ContentPage = "estate";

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

    [Inject] public required IContentService ContentService { get; set; }

    // texts and photos of the content manager, null until they answer or when they cannot be loaded
    private ContentDto.PageContent? _content;

    // ! a quick switch of language can answer out of order, only the last load is kept
    private int _loadVersion;

    private string[] GalleryPhotos => DefaultGalleryPhotos
        .Select((fallback, i) => Value($"gallery.image.{i + 1}", fallback))
        .ToArray();

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += ReloadContentOnLanguageChange;
        await LoadContentAsync();
    }

    private async Task LoadContentAsync()
    {
        var version = ++_loadVersion;
        var language = await TextProvider.GetCurrentLanguageAsync();
        var result = await ContentService.GetPageAsync(ContentPage, language);
        if (version != _loadVersion)
            return;

        // ! the texts of the site stay when the content cannot be loaded, the page is never blank
        _content = result.IsSuccess ? result.Value : null;
    }

    // value of the content manager, the fallback while it loads or when the field is empty
    private string Value(string fieldKey, string fallback)
    {
        var value = _content?.Get(fieldKey);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    // text of the content manager, the translation of the site as fallback
    private string Content(string fieldKey, string textKey) => Value(fieldKey, Text[textKey]);

    // the guest picked an other language, each language has its own texts
    private void ReloadContentOnLanguageChange(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            await LoadContentAsync();
            StateHasChanged();
        });

    public void Dispose() => TextProvider.LanguageChanged -= ReloadContentOnLanguageChange;
}
