using Shouldly;

namespace Rise.Client.Pages;

public class NotFoundShould : BunitContext
{
    [Fact]
    public void ShowTheMessageAndAButtonBackToTheHome()
    {
        var cut = Render<NotFound>();

        cut.Find("h1").TextContent.ShouldBe("Page not found");
        cut.Find(".not-found-text").TextContent.ShouldBe("The page you are looking for does not exist or has been moved.");
        var home = cut.Find("a.not-found-home");
        home.GetAttribute("href").ShouldBe("");
        home.TextContent.Trim().ShouldBe("Back to home");
    }
}
