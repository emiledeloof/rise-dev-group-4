using Rise.Client.Common;

namespace Rise.Client.Contact;

/// <summary>
/// Location overview, interactive Google Maps embed, direct routing link, and nearby points of interest shown on the Contact page.
/// </summary>
public partial class LocationSection : LocalizedComponentBase, IDisposable
{
    public const string AddressLine = "Località Fioredda, 07020 Luogosanto (SS), Sardinia, Italy";

    public const string GoogleMapsDirectionsUrl =
        "https://www.google.com/maps/dir/?api=1&destination=Stazzu+La+Vigna+di+Maria,+Localit%C3%A0+Fioredda,+07020+Luogosanto+SS,+Italy";

    public const string GoogleMapsEmbedUrl =
        "https://maps.google.com/maps?q=Stazzu+La+Vigna+di+Maria,+Localit%C3%A0+Fioredda,+07020+Luogosanto+SS,+Italy&t=&z=13&ie=UTF8&iwloc=&output=embed";

    protected override async Task OnInitializedAsync()
    {
        TextProvider.LanguageChanged += OnLanguageChanged;
        await LoadTextAsync();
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
