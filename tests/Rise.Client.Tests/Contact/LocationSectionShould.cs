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
    public void RenderAddressAndEmbeddedGoogleMap()
    {
        var cut = Render<LocationSection>();

        cut.Find("#location-heading").TextContent.ShouldBe("How to find us");
        cut.Find(".location-address").TextContent.ShouldBe(LocationSection.AddressLine);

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
        link.GetAttribute("rel").ShouldBe("noopener noreferrer");
        link.TextContent.ShouldContain("Open in Google Maps");
    }

    [Fact]
    public void RenderNearbyAirportsSeaAndTownsCategories()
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
    }
}
