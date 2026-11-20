using Microsoft.AspNetCore.Http;
using NSubstitute;
using Rise.Server.Identity;

namespace Rise.Services.Tests.Identity;

/// <summary>
/// tests for the language of the guest read from the Accept-Language header, see <see cref="AcceptLanguageProvider"/>
/// </summary>
public class AcceptLanguageProviderShould
{
    private static AcceptLanguageProvider CreateProvider(HttpContext? httpContext)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        return new AcceptLanguageProvider(accessor);
    }

    [Theory]
    [InlineData("nl-BE,nl;q=0.9,en;q=0.8", "nl")]
    [InlineData("fr", "fr")]
    [InlineData("en;q=0.5,de;q=0.9", "de")]
    [InlineData("es-ES,es;q=0.9,pl;q=0.5", "pl")]
    [InlineData("es-ES", "en")]
    [InlineData("", "en")]
    [InlineData("IT-it", "it")]
    [InlineData("*", "en")]
    [InlineData("not a language", "en")]
    public void PickTheSupportedLanguageWithTheHighestQuality(string header, string expected)
    {
        // arrange
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.AcceptLanguage = header;

        // act
        var language = CreateProvider(httpContext).Language;

        // assert
        language.ShouldBe(expected);
    }

    [Fact]
    public void FallBackToEnglishWithoutRequest()
    {
        // act
        var language = CreateProvider(null).Language;

        // assert
        language.ShouldBe("en");
    }
}
