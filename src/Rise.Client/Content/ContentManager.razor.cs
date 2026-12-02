using Microsoft.AspNetCore.Components;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Content;

public partial class ContentManager
{
    [Inject] public required IContentService ContentService { get; set; }

    private IReadOnlyList<ContentDto.PageSummary>? _pages;
    private string _selectedPageKey = "home";
    private string _selectedLanguage = Languages.Default;
    private string? _errorMessage;

    private ContentDto.PageSummary? SelectedPage
        => _pages?.FirstOrDefault(p => string.Equals(p.PageKey, _selectedPageKey, StringComparison.OrdinalIgnoreCase));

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
    }

    private void SelectPage(string pageKey) => _selectedPageKey = pageKey;

    private void SelectLanguage(string language) => _selectedLanguage = language;
}
