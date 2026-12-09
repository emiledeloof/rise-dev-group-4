using Microsoft.AspNetCore.Components;
using Rise.Shared.Content;

namespace Rise.Client.Common;

/// <summary>
/// public page with texts and photos of the content manager, loaded again in the language the guest picks
/// </summary>
public abstract class ContentPageBase : LocalizedComponentBase, IDisposable
{
    [Inject] public required IContentService ContentService { get; set; }

    /// <summary>
    /// key of the page in the content manager, eg rooms
    /// </summary>
    protected abstract string ContentPage { get; }

    // texts and photos of the content manager, null until they answer or when they cannot be loaded
    private ContentDto.PageContent? _content;

    // ! a quick switch of language can answer out of order, only the last load is kept
    private int _loadVersion;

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
    protected string Value(string fieldKey, string fallback)
    {
        var value = _content?.Get(fieldKey);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    // text of the content manager, the translation of the site as fallback
    protected string Content(string fieldKey, string textKey) => Value(fieldKey, Text[textKey]);

    // the guest picked an other language, each language has its own texts
    private void ReloadContentOnLanguageChange(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            await Task.WhenAll(LoadContentAsync(), OnLanguageChangedAsync());
            StateHasChanged();
        });

    /// <summary>
    /// loads again the other data of the page that comes from the api in the language of the guest, eg the rooms
    /// </summary>
    protected virtual Task OnLanguageChangedAsync() => Task.CompletedTask;

    public void Dispose() => TextProvider.LanguageChanged -= ReloadContentOnLanguageChange;
}
