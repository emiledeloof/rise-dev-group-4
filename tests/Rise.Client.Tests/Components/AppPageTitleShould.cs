using Shouldly;

namespace Rise.Client.Components;

public class AppPageTitleShould
{
    [Theory]
    [InlineData(null, false, "Stazzu La Vigna di Maria")]
    [InlineData("Our rooms", false, "Our rooms | Stazzu La Vigna di Maria")]
    [InlineData("Rates", true, "Rates | Admin – Stazzu La Vigna di Maria")]
    public void AddTheSiteNameToThePageName(string? title, bool admin, string expected)
        => AppPageTitle.Format(title, admin).ShouldBe(expected);
}
