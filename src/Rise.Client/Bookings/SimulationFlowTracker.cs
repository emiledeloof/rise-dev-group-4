using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Rise.Client.Bookings;

/// <summary>
/// Ends an active booking simulation when navigating outside the simulation booking flow pages.
/// </summary>
public class SimulationFlowTracker : ComponentBase, IDisposable
{
    [Inject] public required NavigationManager Navigation { get; set; }
    [Inject] public required IServiceProvider ServiceProvider { get; set; }

    protected override void OnInitialized()
    {
        Navigation.LocationChanged += OnLocationChanged;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        var draft = ServiceProvider.GetService<BookingDraft>();
        if (draft is { IsSimulation: true } && !BookingDraft.IsSimulationRoute(Navigation.ToBaseRelativePath(args.Location)))
            draft.EndSimulation();
    }

    public void Dispose()
    {
        Navigation.LocationChanged -= OnLocationChanged;
    }
}
