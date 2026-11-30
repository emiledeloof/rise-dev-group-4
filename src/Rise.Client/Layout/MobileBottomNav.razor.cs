using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Bookings;
using Rise.Client.Common;

namespace Rise.Client.Layout;

/// <summary>
/// Thumb-friendly fixed bottom navigation bar shown on mobile and tablet guest screens.
/// </summary>
public partial class MobileBottomNav : LocalizedComponentBase, IDisposable
{
    protected override async Task OnInitializedAsync()
    {
        TextProvider.LanguageChanged += OnLanguageChanged;
        await LoadTextAsync();
    }

    private void EndSimulationIfActive()
    {
        ServiceProvider.GetService<BookingDraft>()?.EndSimulation();
    }

    private async void OnLanguageChanged(object? sender, EventArgs e)
    {
        await LoadTextAsync();
        await InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        TextProvider.LanguageChanged -= OnLanguageChanged;
    }
}
