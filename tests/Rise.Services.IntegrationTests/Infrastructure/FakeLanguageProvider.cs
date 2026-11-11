using Rise.Services.Common;

namespace Rise.Services.IntegrationTests.Infrastructure;

/// <summary>language of the guest for the tests, english unless a test asks for another one</summary>
public class FakeLanguageProvider(string language = "en") : ILanguageProvider
{
    /// <summary>two letter code of the language</summary>
    public string Language { get; } = language;
}
