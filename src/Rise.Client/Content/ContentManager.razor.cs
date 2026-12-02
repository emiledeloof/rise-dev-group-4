using Microsoft.AspNetCore.Components;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Content;

public partial class ContentManager
{
    // * pages whose public page already reads its images from the content, the others follow in their own stories
    private static readonly HashSet<string> PagesWithImageSlots = new(StringComparer.OrdinalIgnoreCase) { "home" };

    // white logo of the hero, shown on a dark preview so the admin can see it
    private const string LogoField = "hero.logo";

    [Inject] public required IContentService ContentService { get; set; }

    private IReadOnlyList<ContentDto.PageSummary>? _pages;
    private string _selectedPageKey = "home";
    private string _selectedLanguage = Languages.Default;
    private string? _errorMessage;

    // content of the selected page in the selected language, null while loading
    private ContentDto.PageContent? _content;
    private string? _contentError;

    // ! a quick switch of language can answer out of order, only the last load is kept
    private int _loadVersion;

    // image being saved and the result of the last save
    private string? _savingField;
    private string? _status;
    private bool _statusIsError;

    private ContentDto.PageSummary? SelectedPage
        => _pages?.FirstOrDefault(p => string.Equals(p.PageKey, _selectedPageKey, StringComparison.OrdinalIgnoreCase));

    private bool HasImageSlots => PagesWithImageSlots.Contains(_selectedPageKey);

    private IEnumerable<ContentDto.Entry> ImageEntries
        => _content?.Entries.Where(e => e.Type == ContentDto.ImageType) ?? [];

    private bool IsEnglish => _selectedLanguage == Languages.Default;

    // the remove btn brings the slot back to its fallback, the English image or the photo shipped with the site
    private string ClearText => IsEnglish ? "Use the default image" : "Use the English image";

    protected override async Task OnInitializedAsync()
    {
        var pagesResult = await ContentService.GetPagesAsync();
        if (!pagesResult.IsSuccess)
        {
            _pages = [];
            _errorMessage = "Could not load editable pages.";
            return;
        }

        _pages = pagesResult.Value.Items;
        if (_pages.Count > 0)
            _selectedPageKey = _pages[0].PageKey;

        await LoadContentAsync();
    }

    private Task SelectPage(string pageKey)
    {
        _selectedPageKey = pageKey;
        return LoadContentAsync();
    }

    private Task SelectLanguage(string language)
    {
        _selectedLanguage = language;
        return LoadContentAsync();
    }

    private async Task LoadContentAsync()
    {
        var version = ++_loadVersion;
        _content = null;
        _contentError = null;
        _status = null;

        if (!HasImageSlots)
            return;

        var result = await ContentService.GetPageAsync(_selectedPageKey, _selectedLanguage);
        if (version != _loadVersion)
            return;

        if (result.IsSuccess)
            _content = result.Value;
        else
            _contentError = "The images of this page could not be loaded, please try again.";
    }

    private bool IsSameAsEnglish(ContentDto.Entry entry) => !IsEnglish && entry.IsFallback;

    // nothing to remove when the slot already shows its fallback
    private bool CanClear(ContentDto.Entry entry)
        => IsEnglish ? entry.Value != entry.DefaultValue : !entry.IsFallback;

    private static string SlotId(ContentDto.Entry entry) => $"cm-{entry.FieldKey.Replace('.', '-')}";

    // * saves this image only, an empty value goes back to the English image or to the default one
    private async Task SaveImageAsync(ContentDto.Entry entry, string? url)
    {
        var language = _selectedLanguage;
        _savingField = entry.FieldKey;
        _status = null;
        try
        {
            var result = await ContentService.UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = _selectedPageKey,
                Language = language,
                Entries = [new ContentRequest.UpdateEntry { FieldKey = entry.FieldKey, Value = url ?? string.Empty }],
            });

            if (!result.IsSuccess)
            {
                _status = $"{entry.Label} could not be saved, please try again.";
                _statusIsError = true;
                return;
            }

            // ! the admin may have switched language meanwhile, the screen then already shows the other one
            if (language == _selectedLanguage)
                _content = result.Value;

            _status = $"{entry.Label} saved for {Languages.Names[language]}.";
            _statusIsError = false;
        }
        finally
        {
            _savingField = null;
        }
    }
}
