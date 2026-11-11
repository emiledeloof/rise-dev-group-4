using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Rise.Client.Components;

/// <summary>popup around an admin form, seen at once even when the page has a long list above it</summary>
public partial class AdminDialog
{
    private ElementReference _dialog;

    /// <summary>the form shown in the popup</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>id of the title of the form, screen readers use it as the name of the popup</summary>
    [Parameter] public string? LabelledBy { get; set; }

    /// <summary>called on a click next to the popup or on escape, does the same as the cancel button of the form</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // only on open, later renders must not steal the focus from the field being filled
        if (firstRender)
            await _dialog.FocusAsync();
    }

    private async Task CloseOnEscapeAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
            await OnClose.InvokeAsync();
    }
}
