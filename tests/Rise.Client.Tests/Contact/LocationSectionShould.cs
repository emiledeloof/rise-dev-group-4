using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Contact;

/// <summary>
/// bUnit tests for <see cref="LocationSection"/> on the Contact page.
/// </summary>
public class LocationSectionShould : BunitContext
{
    public LocationSectionShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    [Fact]
    public void NotLoadGoogleMapIframeBeforeVisitorConsents()
    {
        var cut = Render<LocationSection>();

        cut.Find("#location-heading").TextContent.ShouldBe("How to find us");
        cut.Find(".location-address").TextContent.ShouldBe(LocationSection.AddressLine);
        cut.FindAll("iframe.location-map").ShouldBeEmpty();

        var placeholder = cut.Find(".location-map-placeholder");
        placeholder.TextContent.ShouldContain("Google Maps");
        placeholder.TextContent.ShouldContain("IP address");
        cut.Find("button.location-show-map-btn").TextContent.ShouldContain("Show map");
    }

    [Fact]
    public void LoadEmbeddedGoogleMapAfterClickingShowMap()
    {
        var cut = Render<LocationSection>();

        cut.Find("button.location-show-map-btn").Click();

        cut.FindAll(".location-map-placeholder").ShouldBeEmpty();
        var iframe = cut.Find("iframe.location-map");
        iframe.GetAttribute("src").ShouldBe(LocationSection.GoogleMapsEmbedUrl);
        iframe.GetAttribute("title").ShouldNotBeNullOrWhiteSpace();
        iframe.GetAttribute("loading").ShouldBe("lazy");
    }

    [Fact]
    public void RenderDirectGoogleMapsRoutingLink()
    {
        var cut = Render<LocationSection>();

        var link = cut.Find("a.location-directions-link");
        link.GetAttribute("href").ShouldBe(LocationSection.GoogleMapsDirectionsUrl);
        link.GetAttribute("target").ShouldBe("_blank");
        link.GetAttribute("rel").ShouldBe("noopener noreferrer nofollow");
        link.TextContent.ShouldContain("Open in Google Maps");
    }

    [Fact]
    public void RenderNearbyAirportsSeaAndTownsWithRouteLinks()
    {
        var cut = Render<LocationSection>();

        var categories = cut.FindAll(".location-nearby-card");
        categories.Count.ShouldBe(3);

        var text = cut.Find(".location-nearby").TextContent;
        text.ShouldContain("Olbia Costa Smeralda Airport (OLB)");
        text.ShouldContain("Alghero-Fertilia Airport (AHO)");
        text.ShouldContain("Rena Majore");
        text.ShouldContain("Tempio Pausania");
        text.ShouldContain("Luogosanto");

        var routeLinks = cut.FindAll("a.location-nearby-link");
        routeLinks.Count.ShouldBe(12);
        foreach (var routeLink in routeLinks)
        {
            routeLink.GetAttribute("href").ShouldStartWith("https://www.google.com/maps/dir/?api=1&origin=");
            routeLink.GetAttribute("target").ShouldBe("_blank");
            routeLink.GetAttribute("rel").ShouldBe("noopener noreferrer nofollow");
        }

        // Hubs route TO the estate; beaches & towns route FROM the estate.
        var encodedEstate = Uri.EscapeDataString("Stazzu La Vigna di Maria, Località Fioredda, 07020 Luogosanto SS, Italy");
        categories[0].QuerySelectorAll("a.location-nearby-link")
            .ShouldAllBe(link => link.GetAttribute("href")!.Contains($"destination={encodedEstate}", StringComparison.Ordinal));
        categories[1].QuerySelectorAll("a.location-nearby-link")
            .ShouldAllBe(link => link.GetAttribute("href")!.Contains($"origin={encodedEstate}", StringComparison.Ordinal));
        categories[2].QuerySelectorAll("a.location-nearby-link")
            .ShouldAllBe(link => link.GetAttribute("href")!.Contains($"origin={encodedEstate}", StringComparison.Ordinal));
    }
}
