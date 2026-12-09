using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Client.Components;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Content;

public partial class ContentManager
{
    // * pages whose public page already reads its images from the content, the others follow in their own stories
    private static readonly HashSet<string> PagesWithImageSlots = new(StringComparer.OrdinalIgnoreCase) { "home", "estate", "rooms" };

    // * pages whose public page already reads its texts from the content
    private static readonly HashSet<string> PagesWithTextFields = new(StringComparer.OrdinalIgnoreCase) { "home", "estate", "rooms" };

    // key of the social media tab, not a page of the content: the links of the footer
    private const string SocialTabKey = "social";

    // key of the legal page, its tab manages the pdfs of the privacy statement and the general terms
    private const string LegalPageKey = "legal";

    // white logo of the hero, shown on a dark preview so the admin can see it
    private const string LogoField = "hero.logo";

    [Inject] public required IContentService ContentService { get; set; }

    [Inject] public required ToastService Toasts { get; set; }

    private IReadOnlyList<ContentDto.PageSummary>? _pages;
    private string _selectedPageKey = "home";
    private string _selectedLanguage = Languages.Default;
    private string? _errorMessage;

    // content of the selected page in the selected language, null while loading
    private ContentDto.PageContent? _content;
    private string? _contentError;

    // ! a quick switch of language can answer out of order, only the last load is kept
    private int _loadVersion;

    // image being saved, its slot shows saving...
    private string? _savingField;

    // English image waiting for the choice of the admin, null while no dialog is open
    private PendingImage? _pendingImage;
    private bool _englishOnly;

    // asks before unsaved texts are lost by an other page, an other language or a link
    private UnsavedChangesGuard _guard = default!;

    // texts of the form, what the admin typed next to what is published, empty for a page without texts
    private List<TextField> _texts = [];
    private EditContext? _textContext;
    private ValidationMessageStore? _textErrors;
    private string? _textError;
    private bool _isSavingTexts;

    // save & translate runs, its btn shows the spinner, the save btn not
    private bool _isTranslatingTexts;

    // the translate dialog is open
    private bool _confirmTranslate;

    private ContentDto.PageSummary? SelectedPage
        => _pages?.FirstOrDefault(p => string.Equals(p.PageKey, _selectedPageKey, StringComparison.OrdinalIgnoreCase));

    private bool HasImageSlots => PagesWithImageSlots.Contains(_selectedPageKey);

    private bool HasTextFields => PagesWithTextFields.Contains(_selectedPageKey);

    private bool HasContent => HasImageSlots || HasTextFields;

    private bool IsSocialTab => _selectedPageKey == SocialTabKey;

    private bool IsLegalTab => string.Equals(_selectedPageKey, LegalPageKey, StringComparison.OrdinalIgnoreCase);

    private IEnumerable<ContentDto.Entry> ImageEntries
        => _content?.Entries.Where(e => e.Type == ContentDto.ImageType) ?? [];

    private bool IsEnglish => _selectedLanguage == Languages.Default;

    // the remove btn brings the slot back to its fallback, the English image or the photo shipped with the site
    private string ClearText => IsEnglish ? "Use the default image" : "Use the English image";

    private bool HasUnsavedTexts => _texts.Any(t => t.IsChanged);

    // * the translation uses the saved texts, a text that still shows English is skipped, so a language needs one of its own
    private string? TranslateBlockedReason
        => HasUnsavedTexts ? "Save your changes first, the translation uses the saved texts."
            : !IsEnglish && _texts.All(t => t.Entry.IsFallback) ? $"Every {Languages.Names[_selectedLanguage]} text still shows the English one, save one of its own first."
            : null;

    // the texts per section of the page, eg hero, story or places, in the order of the page
    private IEnumerable<TextSection> TextSections => _texts
        .GroupBy(t => t.Entry.FieldKey.Split('.')[0])
        .Select(g => new TextSection(char.ToUpperInvariant(g.Key[0]) + g.Key[1..], g.ToList()));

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

    private async Task SelectPage(string pageKey)
    {
        if (pageKey == _selectedPageKey || !await _guard.ConfirmDiscardAsync())
            return;

        _selectedPageKey = pageKey;
        await LoadContentAsync();
    }

    private async Task SelectLanguage(string language)
    {
        if (language == _selectedLanguage || !await _guard.ConfirmDiscardAsync())
            return;

        _selectedLanguage = language;
        await LoadContentAsync();
    }

    private async Task LoadContentAsync()
    {
        var version = ++_loadVersion;
        _content = null;
        _contentError = null;
        BuildTextForm();

        if (!HasContent)
            return;

        var result = await ContentService.GetPageAsync(_selectedPageKey, _selectedLanguage);
        if (version != _loadVersion)
            return;

        if (result.IsSuccess)
        {
            _content = result.Value;
            BuildTextForm();
        }
        else
        {
            _contentError = "The content of this page could not be loaded, please try again.";
        }
    }

    private void OpenTranslateDialog() => _confirmTranslate = true;

    private void CloseTranslateDialog() => _confirmTranslate = false;

    private Task<Result<IEnumerable<string>>> TranslatePageAsync()
        => ContentService.TranslatePageAsync(new ContentRequest.Translate { PageKey = _selectedPageKey, Language = _selectedLanguage });

    // the other languages changed, the English one too shows which languages still follow it
    private async Task TranslatedAsync()
    {
        _confirmTranslate = false;
        await LoadContentAsync();
    }

    private bool IsSameAsEnglish(ContentDto.Entry entry) => !IsEnglish && entry.IsFallback;

    // nothing to remove when the slot already shows its fallback
    private bool CanClear(ContentDto.Entry entry)
        => IsEnglish ? entry.Value != entry.DefaultValue : !entry.IsFallback;

    private static string SlotId(ContentDto.Entry entry) => $"cm-{entry.FieldKey.Replace('.', '-')}";

    // * an English image that other languages follow asks first whether they change too
    private Task SaveImageAsync(ContentDto.Entry entry, string? url)
    {
        if (IsEnglish && entry.FollowedBy.Count > 0)
        {
            _pendingImage = new PendingImage(entry, url);
            // the languages that follow English change with it, as before, unless the admin says otherwise
            _englishOnly = false;
            return Task.CompletedTask;
        }

        return SaveImageCoreAsync(entry, url, englishOnly: false);
    }

    private Task ConfirmImageAsync()
    {
        if (_pendingImage is not { } pending)
            return Task.CompletedTask;

        _pendingImage = null;
        return SaveImageCoreAsync(pending.Entry, pending.Url, _englishOnly);
    }

    // nothing is saved, the slot keeps showing the published image
    private void CancelImage() => _pendingImage = null;

    // eg Dutch, French and Polish
    private static string LanguageNames(IEnumerable<string> languages)
    {
        var names = languages.Select(l => Languages.Names[l]).ToList();
        return names.Count == 1 ? names[0] : $"{string.Join(", ", names[..^1])} and {names[^1]}";
    }

    // * saves this image only, an empty value goes back to the English image or to the default one
    private async Task SaveImageCoreAsync(ContentDto.Entry entry, string? url, bool englishOnly)
    {
        var language = _selectedLanguage;
        var scope = englishOnly ? "English only"
            : entry.FollowedBy.Count > 0 && language == Languages.Default ? $"English, {LanguageNames(entry.FollowedBy)}"
            : Languages.Names[language];
        _savingField = entry.FieldKey;
        try
        {
            var result = await ContentService.UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = _selectedPageKey,
                Language = language,
                EnglishOnly = englishOnly,
                Entries = [new ContentRequest.UpdateEntry { FieldKey = entry.FieldKey, Value = url ?? string.Empty }],
            });

            var saved = Toasts.FromResult(result,
                $"{entry.Label} saved for {scope}.",
                $"{entry.Label} could not be saved, please try again.");

            // ! the admin may have switched language meanwhile, the screen then already shows the other one
            // the texts keep what the admin typed, an image never touches them
            if (saved && language == _selectedLanguage)
                _content = result.Value;
        }
        finally
        {
            _savingField = null;
        }
    }

    // image picked in English, waiting for the choice of the admin: English only or every language that follows it
    private sealed record PendingImage(ContentDto.Entry Entry, string? Url);

    // ---------- texts ----------

    // a new form with the published texts, after a load and after a save
    private void BuildTextForm()
    {
        _texts = HasTextFields && _content is not null
            ? _content.Entries.Where(e => e.Type == ContentDto.TextType).Select(e => new TextField(e)).ToList()
            : [];
        _textContext = new EditContext(_texts);
        _textErrors = new ValidationMessageStore(_textContext);
        _textError = null;
    }

    private static string TextId(TextField field) => $"cm-text-{field.Entry.FieldKey.Replace('.', '-')}";

    // the paragraphs get a textarea, eg story.text1, estate.body or hero.intro, titles and eyebrows a single line
    private static bool IsLongText(TextField field)
    {
        var name = field.Entry.FieldKey.Split('.')[^1];
        return name is "body" or "intro" || name.StartsWith("text", StringComparison.Ordinal);
    }

    private bool HasError(TextField field) => _textContext?.GetValidationMessages(() => field.Value).Any() == true;

    private void OnTextInput(TextField field, ChangeEventArgs e)
    {
        field.Value = e.Value?.ToString() ?? string.Empty;

        // the msg of a filled in field goes as soon as the admin types
        if (!string.IsNullOrWhiteSpace(field.Value) && HasError(field))
        {
            _textErrors!.Clear(FieldIdentifier.Create(() => field.Value));
            _textContext!.NotifyValidationStateChanged();
        }
    }

    private void DiscardTexts()
    {
        foreach (var field in _texts)
            field.Value = field.Entry.Value;
        _textErrors?.Clear();
        _textContext?.NotifyValidationStateChanged();
        _textError = null;
    }

    private Task SaveTextsAsync() => SaveTextsCoreAsync(translate: false);

    private Task SaveAndTranslateTextsAsync() => SaveTextsCoreAsync(translate: true);

    // * saves the changed texts of the selected language only, an empty text is refused before anything is sent,
    // with translate the saved texts then go into the other languages too
    private async Task SaveTextsCoreAsync(bool translate)
    {
        if (_textContext is null || _textErrors is null || _isSavingTexts)
            return;

        _textErrors.Clear();
        _textError = null;

        var empty = _texts.Where(t => string.IsNullOrWhiteSpace(t.Value)).ToList();
        foreach (var field in empty)
            _textErrors.Add(() => field.Value, $"{field.Entry.Label} is required.");
        _textContext.NotifyValidationStateChanged();

        if (empty.Count > 0)
        {
            _textError = "Please fill in every text before saving, nothing was published.";
            return;
        }

        // ! only the changed texts, an untouched text of an other language keeps following the English one
        var changed = _texts.Where(t => t.IsChanged).ToList();
        if (changed.Count == 0)
            return;

        var pageKey = _selectedPageKey;
        var language = _selectedLanguage;
        _isSavingTexts = true;
        _isTranslatingTexts = translate;
        try
        {
            var result = await ContentService.UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = pageKey,
                Language = language,
                Entries = changed.Select(t => new ContentRequest.UpdateEntry { FieldKey = t.Entry.FieldKey, Value = t.Value.Trim() }).ToList(),
            });

            if (result.IsSuccess)
            {
                if (pageKey == _selectedPageKey && language == _selectedLanguage)
                {
                    _content = result.Value;
                    BuildTextForm();
                }

                if (translate)
                    await TranslateSavedTextsAsync(pageKey, language, changed.Select(t => t.Entry.FieldKey).ToList());
                else
                    Toasts.Success($"{SelectedPage?.Title} texts saved for {Languages.Names[language]}.");
                return;
            }

            // the server names an empty text by its field key, its msg goes under that field
            foreach (var error in result.ValidationErrors)
            {
                var field = _texts.FirstOrDefault(t => t.Entry.FieldKey == error.Identifier);
                if (field is not null)
                    _textErrors.Add(() => field.Value, error.ErrorMessage);
            }
            _textContext.NotifyValidationStateChanged();
            _textError = result.FirstError("The texts could not be saved, please try again.");
        }
        finally
        {
            _isSavingTexts = false;
            _isTranslatingTexts = false;
        }
    }

    // ! the texts are saved already, a failed translation only leaves the other languages as they were
    private async Task TranslateSavedTextsAsync(string pageKey, string language, List<string> fieldKeys)
    {
        var saved = $"{SelectedPage?.Title} texts saved for {Languages.Names[language]}";
        var result = await ContentService.TranslatePageAsync(new ContentRequest.Translate
        {
            PageKey = pageKey,
            Language = language,
            FieldKeys = fieldKeys,
        });

        if (result.IsSuccess)
            Toasts.Success($"{saved} and translated into {LanguageNames(result.Value)}.");
        else
            Toasts.Error($"{saved}, but the translation failed, the other languages are unchanged.");
    }

    // one text of the form, Value is what the admin typed, Entry what the guests see
    private sealed class TextField(ContentDto.Entry entry)
    {
        public ContentDto.Entry Entry { get; } = entry;

        public string Value { get; set; } = entry.Value;

        public bool IsChanged => Value.Trim() != Entry.Value;
    }

    private sealed record TextSection(string Title, List<TextField> Fields);
}
