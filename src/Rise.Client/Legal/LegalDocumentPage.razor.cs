using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Shared.Legal;

namespace Rise.Client.Legal;

/// <summary>
/// shows the pdf of a legal text in the language of the guest, the main version when it has no translation
/// </summary>
/// <example>
/// <code>&lt;LegalDocumentPage Kind="LegalDocumentKind.PrivacyStatement" Title="@Text["PrivacyStatement"]" /&gt;</code>
/// </example>
public partial class LegalDocumentPage : IDisposable
{
    [Inject] public required ILegalDocumentService LegalDocumentService { get; set; }

    /// <summary>which legal text the page shows</summary>
    [Parameter, EditorRequired] public LegalDocumentKind Kind { get; set; }

    /// <summary>title of the page in the language of the guest</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    // every live pdf, kept so a change of language picks again without a call
    private List<LegalDocumentDto.Version> _versions = [];
    private LegalDocumentDto.Version? _document;
    private bool _isOriginalVersion;
    private string _language = Shared.Common.Languages.Default;
    private bool _loading = true;
    private bool _loadFailed;

    // date of the upload in the words of the language of the guest, eg 3 December 2026
    private string UpdatedOn
    {
        get
        {
            var date = _document!.UploadedAt.ToLocalTime();
            try
            {
                return date.ToString("D", CultureInfo.GetCultureInfo(_language));
            }
            catch (CultureNotFoundException)
            {
                // ! webassembly only loads the culture data of some languages, a missing one must not break the page
                return date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            }
        }
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += PickAgainOnLanguageChange;
        _language = await TextProvider.GetCurrentLanguageAsync();

        var result = await LegalDocumentService.GetIndexAsync();
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadFailed = true;
            return;
        }

        _versions = result.Value.Versions;
        Pick();
    }

    // the translation of the guest, else the main version; the note only when the text exists in other languages
    private void Pick()
    {
        _document = LegalDocumentDto.Pick(_versions, Kind, _language);
        _isOriginalVersion = _document is { IsMainVersion: true }
            && _versions.Any(v => v.Kind == Kind && !v.IsMainVersion);
    }

    // the guest picked an other language, the texts and maybe the pdf change
    private void PickAgainOnLanguageChange(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            await LoadTextAsync();
            _language = await TextProvider.GetCurrentLanguageAsync();
            Pick();
            StateHasChanged();
        });

    public void Dispose() => TextProvider.LanguageChanged -= PickAgainOnLanguageChange;
}
