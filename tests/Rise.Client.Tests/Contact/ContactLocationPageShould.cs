using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Contact;

/// <summary>
/// Verifies that the public <see cref="Pages.Contact"/> page includes the location section.
/// </summary>
public class ContactLocationPageShould : BunitContext
{
    public ContactLocationPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    [Fact]
    public void IncludeLocationMapConsentAndDirectionsAsPartOfContactPage()
    {
        var cut = Render<Pages.Contact>();

        cut.Find("#location");
        cut.FindAll("iframe.location-map").ShouldBeEmpty();
        cut.Find("button.location-show-map-btn");
        cut.Find("a.location-directions-link").GetAttribute("href").ShouldBe(LocationSection.GoogleMapsDirectionsUrl);
    }
}
