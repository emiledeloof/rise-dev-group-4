using Shouldly;

namespace Rise.Client.Components;

public class AnchorLinkShould : BunitContext
{
    [Fact]
    public void ScrollToTheSectionAfterTheHash()
    {
        JSInterop.SetupVoid("scrollToSection", "all-rooms");
        var cut = Render<AnchorLink>(p => p.Add(x => x.Href, "rooms#all-rooms"));

        var link = cut.Find("a");
        link.Click();

        link.GetAttribute("href").ShouldBe("rooms#all-rooms");
        JSInterop.VerifyInvoke("scrollToSection").Arguments.ShouldBe(["all-rooms"]);
    }
}
