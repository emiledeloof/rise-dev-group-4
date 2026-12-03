using Microsoft.AspNetCore.Components;
using Rise.Client.Common;

namespace Rise.Client.Components;

/// <summary>
/// shows the toasts of the <see cref="ToastService"/>, at the bottom on phones and top right from tablets on
/// </summary>
public partial class ToastHost : IDisposable
{
    /// <summary>
    /// the toasts to show, filled by the pages
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    /// <summary>
    /// renders again each time a toast comes or goes
    /// </summary>
    protected override void OnInitialized() => Toasts.Changed += Refresh;

    // ! the auto close runs after a delay, outside the render of a page
    private void Refresh() => InvokeAsync(StateHasChanged);

    /// <summary>
    /// stops listening when the layout goes away
    /// </summary>
    public void Dispose() => Toasts.Changed -= Refresh;
}
