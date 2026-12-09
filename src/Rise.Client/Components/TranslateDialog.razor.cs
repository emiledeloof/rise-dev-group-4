using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Common;

namespace Rise.Client.Components;

/// <summary>
/// asks to machine translate the saved texts of one language into all other languages,
/// shows the error while it stays open and a toast when it worked
/// </summary>
public partial class TranslateDialog
{
    [Inject] public required ToastService Toasts { get; set; }

    /// <summary>code of the language whose saved texts are translated</summary>
    [Parameter, EditorRequired] public string Language { get; set; } = Languages.Default;

    /// <summary>what is translated, after the language name, eg "version" or "texts of the Home page"</summary>
    [Parameter, EditorRequired] public string What { get; set; } = string.Empty;

    /// <summary>optional end of the hint, eg "placeholders stay as they are."</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>calls the server, answers the translated languages</summary>
    [Parameter, EditorRequired] public Func<Task<Result<IEnumerable<string>>>> Translate { get; set; } = default!;

    /// <summary>called after a successful translation, the page closes the dialog and reloads its texts</summary>
    [Parameter] public EventCallback OnTranslated { get; set; }

    /// <summary>called on cancel, never while the translation runs</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    private bool _translating;
    private string? _error;

    private IEnumerable<string> OtherLanguageNames =>
        Languages.Supported.Where(l => l != Language).Select(l => Languages.Names[l]);

    private async Task TranslateAsync()
    {
        if (_translating)
            return;

        _translating = true;
        _error = null;
        var result = await Translate();
        _translating = false;

        if (result.IsSuccess)
        {
            Toasts.Success($"Translated into {string.Join(", ", OtherLanguageNames)}.");
            await OnTranslated.InvokeAsync();
        }
        else
        {
            // ! the server saves nothing when a translation fails, the texts of the other languages are unchanged
            _error = result.FirstError("The translation failed, no text was changed.");
        }
    }

    private async Task CloseAsync()
    {
        // the request keeps running on the server, closing while it runs would hide its outcome
        if (_translating)
            return;

        await OnClose.InvokeAsync();
    }
}
