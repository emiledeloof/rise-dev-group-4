using Microsoft.AspNetCore.Components;

namespace Rise.Client.Components;

/// <summary>
/// shared on/off slider, use it for every activate and deactivate in the admin tables
/// it is disabled while the parent handles the change and goes back when the parent does not accept it
/// </summary>
/// <example>
/// <code>
/// &lt;ToggleSwitch Checked="@rate.IsActive" CheckedChanged="v =&gt; SetActiveAsync(rate, v)" Label="Deactivate Standard" /&gt;
/// &lt;ToggleSwitch @bind-Checked="_withVatDetails" Label="VAT details" /&gt;
/// </code>
/// </example>
public partial class ToggleSwitch
{
    // bumped to render the input again with the real state
    private int _version;

    // true while the parent handles the change, blocks double clicks
    private bool _isBusy;

    /// <summary>
    /// on or off
    /// </summary>
    [Parameter] public bool Checked { get; set; }

    /// <summary>
    /// called with the new value, the parent sets Checked when it accepts the change
    /// </summary>
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }

    /// <summary>
    /// aria label of the switch, eg Deactivate Breakfast
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// greys out the switch and blocks changes
    /// </summary>
    [Parameter] public bool IsDisabled { get; set; }

    /// <summary>
    /// extra css classes added after toggle-switch
    /// </summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// any other html attr passed to the input, eg aria-describedby
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public Dictionary<string, object>? AdditionalAttributes { get; set; }

    private string CssClass => string.IsNullOrWhiteSpace(Class) ? "toggle-switch" : $"toggle-switch {Class}";

    private async Task OnChangeAsync(ChangeEventArgs args)
    {
        if (args.Value is not bool value || value == Checked || _isBusy)
            return;

        _isBusy = true;
        try
        {
            await CheckedChanged.InvokeAsync(value);
        }
        finally
        {
            _isBusy = false;

            // the parent kept the old value, the browser already moved the slider, so render it again
            if (Checked != value)
                _version++;
        }
    }
}
