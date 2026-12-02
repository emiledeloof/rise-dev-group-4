using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Bookings;
using Rise.Client.Common;

namespace Rise.Client.Components;

public partial class NavBar : LocalizedComponentBase, IDisposable
{
    // id shared by the burger btn (aria-controls) and the menu it opens
    private const string MenuId = "site-menu";

    // only used on small screens, on desktop bulma always shows the menu
    private bool _isMenuOpen;

    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IServiceProvider ServiceProvider { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        // * a click on a link changes the url, the menu closes so the guest sees the new page
        Navigation.LocationChanged += CloseOnNavigation;
    }

    private void ToggleMenu() => _isMenuOpen = !_isMenuOpen;

    private void CloseOnEscape(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
            _isMenuOpen = false;
    }

    private void CloseOnNavigation(object? sender, LocationChangedEventArgs args)
    {
        if (!_isMenuOpen)
            return;

        _isMenuOpen = false;
        InvokeAsync(StateHasChanged);
    }

    private void EndSimulationIfActive()
    {
        ServiceProvider.GetService<BookingDraft>()?.EndSimulation();
    }

    public void Dispose()
    {
        Navigation.LocationChanged -= CloseOnNavigation;
    }
}
