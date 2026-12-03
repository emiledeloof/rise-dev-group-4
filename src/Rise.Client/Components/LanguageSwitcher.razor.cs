using Microsoft.AspNetCore.Components;
using Rise.Shared.Common;

namespace Rise.Client.Components;

/// <summary>
/// shared EN FR NL ... btns of the admin pages, picks the language of the content that is edited
/// not to be mixed up with <see cref="LanguageSelector"/>, which switches the language of the website itself
/// </summary>
/// <example>
/// <code>
/// &lt;LanguageSwitcher Selected="@_selectedLanguage" OnSelect="SelectLanguage" /&gt;
/// &lt;LanguageSwitcher Selected="@_selectedLanguage" OnSelect="SelectLanguageAsync" Disabled="@IsDirty" DisabledTitle="Save your changes first" /&gt;
/// </code>
/// </example>
public partial class LanguageSwitcher
{
    /// <summary>
    /// code of the active language, eg fr
    /// </summary>
    [Parameter] public string Selected { get; set; } = Languages.Default;

    /// <summary>
    /// called with the code of the clicked language
    /// </summary>
    [Parameter] public EventCallback<string> OnSelect { get; set; }

    /// <summary>
    /// blocks every btn, eg while there are unsaved changes
    /// </summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// hovercard of the btns while disabled, eg why, the language name otherwise
    /// </summary>
    [Parameter] public string? DisabledTitle { get; set; }
}
