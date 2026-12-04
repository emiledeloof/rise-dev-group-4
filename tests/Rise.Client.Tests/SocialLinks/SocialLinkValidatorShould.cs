using Rise.Shared.SocialLinks;
using Shouldly;

namespace Rise.Client.SocialLinks;

public class SocialLinkValidatorShould
{
    private static SocialLinkRequest.Create Valid() => new()
    {
        Name = "Instagram",
        Url = "https://www.instagram.com/stazzu",
        LogoUrl = "api/media/3",
    };

    private static IEnumerable<string> ErrorsOf(SocialLinkRequest.Create request)
        => new SocialLinkRequest.Create.Validator().Validate(request).Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");

    [Fact]
    public void AcceptAValidLink() => ErrorsOf(Valid()).ShouldBeEmpty();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireAName(string name)
    {
        var request = Valid();
        request.Name = name;

        ErrorsOf(request).ShouldBe(["Name: A name is required, for example Instagram."]);
    }

    [Fact]
    public void RefuseATooLongName()
    {
        var request = Valid();
        request.Name = new string('a', SocialLinkRequest.NameMaxLength + 1);

        ErrorsOf(request).ShouldBe(["Name: The name cannot exceed 50 characters."]);
    }

    [Fact]
    public void RequireALink()
    {
        var request = Valid();
        request.Url = " ";

        ErrorsOf(request).ShouldBe(["Url: A link is required."]);
    }

    [Theory]
    [InlineData("www.instagram.com/stazzu")]
    [InlineData("instagram")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:info@example.com")]
    public void RefuseALinkThatIsNotAWebAddress(string url)
    {
        var request = Valid();
        request.Url = url;

        ErrorsOf(request).ShouldHaveSingleItem().ShouldStartWith("Url: The link must be a full web address");
    }

    [Fact]
    public void RefuseATooLongLink()
    {
        var request = Valid();
        request.Url = "https://example.com/" + new string('a', SocialLinkRequest.UrlMaxLength);

        ErrorsOf(request).ShouldBe(["Url: The link cannot exceed 500 characters."]);
    }

    [Fact]
    public void RequireALogo()
    {
        var request = Valid();
        request.LogoUrl = "";

        ErrorsOf(request).ShouldBe(["LogoUrl: A logo is required, upload one or choose it from the library."]);
    }

    [Theory]
    [InlineData("images/logo/emblem.png")]
    [InlineData("https://example.com/logo.png")]
    [InlineData("api/media/0")]
    [InlineData("api/media/abc")]
    public void RefuseALogoThatIsNotInTheLibrary(string logo)
    {
        var request = Valid();
        request.LogoUrl = logo;

        ErrorsOf(request).ShouldBe(["LogoUrl: The logo must be an image of the media library."]);
    }

    [Fact]
    public void RequireTheIdOfTheEditedLink()
    {
        var edit = new SocialLinkRequest.Edit { Name = "Instagram", Url = "https://instagram.com/x", LogoUrl = "api/media/1" };

        new SocialLinkRequest.Edit.Validator().Validate(edit).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("SocialLinkId");
    }

    [Theory]
    [InlineData("api/media/12", 12)]
    [InlineData(" api/media/7 ", 7)]
    [InlineData("images/a.png", null)]
    public void ReadTheMediaIdOfALogo(string logo, int? id) => SocialLinkRequest.MediaId(logo).ShouldBe(id);
}
