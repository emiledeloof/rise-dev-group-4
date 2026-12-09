using Rise.Domain.SocialLinks;

namespace Rise.Domain.Tests.SocialLinks;

public class SocialLinkShould
{
    private const string Url = "https://www.instagram.com/stazzu";
    private const string Logo = "api/media/3";

    [Fact]
    public void KeepTheTrimmedNameLinkAndLogo()
    {
        var link = new SocialLink("  Instagram ", $" {Url} ", " api/media/3 ");

        link.Name.ShouldBe("Instagram");
        link.Url.ShouldBe(Url);
        link.LogoUrl.ShouldBe(Logo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireAName(string? name)
        => Should.Throw<ArgumentException>(() => new SocialLink(name!, Url, Logo));

    [Fact]
    public void RefuseATooLongName()
        => Should.Throw<ArgumentException>(() => new SocialLink(new string('a', SocialLink.NameMaxLength + 1), Url, Logo));

    [Theory]
    [InlineData("www.instagram.com/stazzu")]
    [InlineData("instagram")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/stazzu")]
    public void RefuseALinkThatIsNotAWebAddress(string url)
        => Should.Throw<ArgumentException>(() => new SocialLink("Instagram", url, Logo));

    [Fact]
    public void AcceptAnHttpLink()
        => new SocialLink("Blog", "http://blog.example.com", Logo).Url.ShouldBe("http://blog.example.com");

    [Fact]
    public void RefuseATooLongLink()
        => Should.Throw<ArgumentException>(() =>
            new SocialLink("Instagram", "https://example.com/" + new string('a', SocialLink.UrlMaxLength), Logo));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void RequireALogo(string? logo)
        => Should.Throw<ArgumentException>(() => new SocialLink("Instagram", Url, logo!));

    [Fact]
    public void ChangeItsFields()
    {
        var link = new SocialLink("Instagram", Url, Logo);

        link.Name = "LinkedIn";
        link.Url = "https://www.linkedin.com/company/stazzu";
        link.LogoUrl = "api/media/4";

        link.Name.ShouldBe("LinkedIn");
        link.Url.ShouldBe("https://www.linkedin.com/company/stazzu");
        link.LogoUrl.ShouldBe("api/media/4");
    }
}
