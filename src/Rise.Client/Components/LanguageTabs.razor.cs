using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Shared.Common;

namespace Rise.Client.Components;

/// <summary>
/// one tab per language of the site around the translatable fields of an admin form, english first
/// the fields that are the same in every language go below the tabs, not in them
/// </summary>
/// <example>
/// <code>
/// &lt;LanguageTabs HasText="HasTranslation" Context="language"&gt;
///     @if (language == Languages.Default) { english fields } else { fields of _form.Translations[language] }
/// &lt;/LanguageTabs&gt;
/// </code>
/// </example>
public partial class LanguageTabs : IDisposable
{
    /// <summary>
    /// fields of one language, called with its code, eg nl
    /// </summary>
    [Parameter, EditorRequired] public required RenderFragment<string> ChildContent { get; set; }

    /// <summary>
    /// true when the language has a text, its tab gets a dot so the admin sees what is still missing
    /// </summary>
    [Parameter] public Func<string, bool>? HasText { get; set; }

    // form around the tabs, null outside an EditForm
    [CascadingParameter] private EditContext? EditContext { get; set; }

    private EditContext? _listening;

    private string _active = Languages.Default;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(EditContext, _listening))
            return;

        Dispose();
        _listening = EditContext;
        if (_listening is not null)
            _listening.OnValidationStateChanged += ShowEnglishOnError;
    }

    // ! the required english fields live in the english tab, an error there must never hide behind an other tab
    private void ShowEnglishOnError(object? sender, ValidationStateChangedEventArgs e)
    {
        if (_active == Languages.Default || !EditContext!.GetValidationMessages().Any())
            return;

        _active = Languages.Default;
        StateHasChanged();
    }

    public void Dispose()
    {
        if (_listening is not null)
            _listening.OnValidationStateChanged -= ShowEnglishOnError;
    }
}
