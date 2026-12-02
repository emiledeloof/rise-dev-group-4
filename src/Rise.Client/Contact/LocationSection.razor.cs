using Rise.Client.Common;

namespace Rise.Client.Contact;

/// <summary>
/// Location overview, consent-gated Google Maps embed, direct routing links, and nearby points of interest shown on the Contact page.
/// </summary>
public partial class LocationSection : LocalizedComponentBase
{
    public const string AddressLine = "Località Fioredda, 07020 Luogosanto (SS), Sardinia, Italy";

    private const string EstateQuery =
        "Stazzu La Vigna di Maria, Località Fioredda, 07020 Luogosanto SS, Italy";

    public const string GoogleMapsDirectionsUrl =
        "https://www.google.com/maps/dir/?api=1&destination=Stazzu+La+Vigna+di+Maria,+Localit%C3%A0+Fioredda,+07020+Luogosanto+SS,+Italy";

    public const string GoogleMapsEmbedUrl =
        "https://maps.google.com/maps?q=Stazzu+La+Vigna+di+Maria,+Localit%C3%A0+Fioredda,+07020+Luogosanto+SS,+Italy&t=&z=13&ie=UTF8&iwloc=&output=embed";

    public sealed record NearbyPlace(string NameKey, string DistanceKey, string RouteUrl);

    public static string BuildRouteUrl(string origin, string destination) =>
        $"https://www.google.com/maps/dir/?api=1&origin={Uri.EscapeDataString(origin)}&destination={Uri.EscapeDataString(destination)}";

    public static readonly IReadOnlyList<NearbyPlace> AirportsAndPorts =
    [
        new("LocationOlbiaAirport", "LocationOlbiaAirportDist", BuildRouteUrl("Olbia Costa Smeralda Airport, Olbia, Italy", EstateQuery)),
        new("LocationAlgheroAirport", "LocationAlgheroAirportDist", BuildRouteUrl("Alghero-Fertilia Airport, Alghero, Italy", EstateQuery)),
        new("LocationSantaTeresaPort", "LocationSantaTeresaPortDist", BuildRouteUrl("Port of Santa Teresa Gallura, Sardinia, Italy", EstateQuery)),
        new("LocationOlbiaPort", "LocationOlbiaPortDist", BuildRouteUrl("Port of Olbia, Sardinia, Italy", EstateQuery)),
    ];

    public static readonly IReadOnlyList<NearbyPlace> SeaAndBeaches =
    [
        new("LocationVignolaBeach", "LocationVignolaBeachDist", BuildRouteUrl(EstateQuery, "Vignola Mare, Aglientu, Sardinia, Italy")),
        new("LocationRenaMajore", "LocationRenaMajoreDist", BuildRouteUrl(EstateQuery, "Rena Majore Beach, Aglientu, Sardinia, Italy")),
        new("LocationCalaPischina", "LocationCalaPischinaDist", BuildRouteUrl(EstateQuery, "Cala Pischina, Aglientu, Sardinia, Italy")),
        new("LocationCostaParadiso", "LocationCostaParadisoDist", BuildRouteUrl(EstateQuery, "Costa Paradiso, Trinità d'Agultu e Vignola, Sardinia, Italy")),
    ];

    public static readonly IReadOnlyList<NearbyPlace> NearbyTowns =
    [
        new("LocationLuogosanto", "LocationLuogosantoDist", BuildRouteUrl(EstateQuery, "Luogosanto, Sardinia, Italy")),
        new("LocationAglientu", "LocationAglientuDist", BuildRouteUrl(EstateQuery, "Aglientu, Sardinia, Italy")),
        new("LocationTempio", "LocationTempioDist", BuildRouteUrl(EstateQuery, "Tempio Pausania, Sardinia, Italy")),
        new("LocationSantaTeresa", "LocationSantaTeresaDist", BuildRouteUrl(EstateQuery, "Santa Teresa Gallura, Sardinia, Italy")),
    ];

    private bool _showMap;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    private void ShowMap() => _showMap = true;
}
