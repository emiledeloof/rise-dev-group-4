using System.Net;
using Ardalis.Result;
using System.Text;
using Microsoft.Extensions.Options;
using Rise.Services.Translation;

namespace Rise.Services.Tests.Translation;

/// <summary>
/// tests for <see cref="AzureTextTranslator"/>, the call to the Azure AI Translator v3 api
/// </summary>
public class AzureTextTranslatorShould
{
    private const string SampleAnswer = """
        [
          { "translations": [ { "text": "Boeking bevestigd", "to": "nl" } ] },
          { "translations": [ { "text": "<p>Beste <span class=\"notranslate\">{GuestName}</span></p>", "to": "nl" } ] }
        ]
        """;

    private static readonly string[] Dutch = ["nl"];

    private static readonly string[] Texts = ["Booking confirmed", "<p>Dear <span class=\"notranslate\">{GuestName}</span></p>"];

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static (AzureTextTranslator Translator, FakeHandler Handler) Create(
        HttpStatusCode status = HttpStatusCode.OK, string body = SampleAnswer, string? apiKey = "test-key", string? region = "westeurope")
    {
        var settings = new AzureTranslatorOptions { ApiKey = apiKey, Region = region };
        var handler = new FakeHandler(status, body);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(settings.Endpoint) };
        return (new AzureTextTranslator(httpClient, Options.Create(settings)), handler);
    }

    [Fact]
    public async Task SendTheTextsAsHtmlWithTheKeyAndRegionInTheHeaders()
    {
        var (translator, handler) = Create();

        await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        handler.Request!.Method.ShouldBe(HttpMethod.Post);
        handler.Request.RequestUri!.ToString().ShouldBe(
            "https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&from=en&to=nl&textType=html");
        handler.Request.Headers.GetValues("Ocp-Apim-Subscription-Key").Single().ShouldBe("test-key");
        handler.Request.Headers.GetValues("Ocp-Apim-Subscription-Region").Single().ShouldBe("westeurope");
        handler.RequestBody!.ShouldContain("\"Text\":\"Booking confirmed\"");
        // ! the key never goes in the url
        handler.Request.RequestUri.Query.ShouldNotContain("test-key");
    }

    [Fact]
    public async Task LeaveOutTheRegionHeaderForAGlobalResource()
    {
        var (translator, handler) = Create(region: null);

        await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        handler.Request!.Headers.Contains("Ocp-Apim-Subscription-Region").ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnTheTranslationsInTheOrderOfTheTexts()
    {
        var (translator, _) = Create();

        var result = await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Keys.ShouldBe(["nl"]);
        result.Value["nl"].ShouldBe(["Boeking bevestigd", "<p>Beste <span class=\"notranslate\">{GuestName}</span></p>"]);
    }

    [Fact]
    public async Task TranslateIntoAllLanguagesWithOneRequest()
    {
        var (translator, handler) = Create(body: """
            [
              { "translations": [ { "text": "Boeking bevestigd", "to": "nl" }, { "text": "Réservation confirmée", "to": "fr" } ] },
              { "translations": [ { "text": "Beste", "to": "nl" }, { "text": "Cher", "to": "fr" } ] }
            ]
            """);

        var result = await translator.TranslateHtmlAsync(Texts, "en", ["nl", "fr"]);

        handler.Request!.RequestUri!.Query.ShouldBe("?api-version=3.0&from=en&to=nl&to=fr&textType=html");
        result.IsSuccess.ShouldBeTrue();
        result.Value["nl"].ShouldBe(["Boeking bevestigd", "Beste"]);
        result.Value["fr"].ShouldBe(["Réservation confirmée", "Cher"]);
    }

    [Fact]
    public async Task ReturnAnErrorWhenAnswerMissesALanguage()
    {
        var (translator, _) = Create();

        var result = await translator.TranslateHtmlAsync(Texts, "en", ["nl", "fr"]);

        result.Status.ShouldBe(ResultStatus.Error);
    }

    [Fact]
    public async Task ReturnAnErrorWithoutCallingAzureWhenNotConfigured()
    {
        var (translator, handler) = Create(apiKey: " ");

        var result = await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        result.Status.ShouldBe(ResultStatus.Error);
        handler.Request.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnAnErrorWhenAzureRefusesTheRequest()
    {
        var (translator, _) = Create(HttpStatusCode.Unauthorized,
            """{ "error": { "code": 401000, "message": "The request is not authorized." } }""");

        var result = await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        result.Status.ShouldBe(ResultStatus.Error);
    }

    [Fact]
    public async Task ReturnAnErrorWhenAnswerMissesATranslation()
    {
        var (translator, _) = Create(body: """[ { "translations": [ { "text": "Boeking bevestigd", "to": "nl" } ] } ]""");

        var result = await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        result.Status.ShouldBe(ResultStatus.Error);
    }

    [Fact]
    public async Task ReturnAnErrorWhenAnswerIsNoJson()
    {
        var (translator, _) = Create(body: "<html>gateway</html>");

        var result = await translator.TranslateHtmlAsync(Texts, "en", Dutch);

        result.Status.ShouldBe(ResultStatus.Error);
    }
}
