using Rise.Client.Bookings;
using Rise.Client.Common;

namespace Rise.Client.Layout;

/// <summary>
/// Thumb-friendly fixed bottom navigation bar shown on mobile and tablet guest screens.
/// </summary>
public partial class MobileBottomNav : LocalizedComponentBase
{
    protected override Task OnInitializedAsync() => LoadTextAsync();

    private void EndSimulationIfActive()
        => BookingDraft.EndSimulationIfActive(ServiceProvider);
}
