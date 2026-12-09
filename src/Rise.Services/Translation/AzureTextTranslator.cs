using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Rise.Services.Translation;

/// <summary>
/// translates texts with a machine translation service
/// </summary>
public interface ITextTranslator
{
    /// <summary>
    /// the html texts translated from one language into every target language in one go (target language → texts in the same order),
    /// an error when the service can't be reached or misses a translation
    /// markup and elements with class="notranslate" stay as they are
    /// </summary>
    Task<Result<IReadOnlyDictionary<string, IReadOnlyList<string>>>> TranslateHtmlAsync(
        IReadOnlyList<string> texts, string from, IReadOnlyList<string> to, CancellationToken ct = default);
}

/// <summary>
/// Azure AI Translator v3 over http, see https://learn.microsoft.com/azure/ai-services/translator/text-translation/reference/v3/translate
/// </summary>
public class AzureTextTranslator(HttpClient httpClient, IOptions<AzureTranslatorOptions> options) : ITextTranslator
{
    public async Task<Result<IReadOnlyDictionary<string, IReadOnlyList<string>>>> TranslateHtmlAsync(
        IReadOnlyList<string> texts, string from, IReadOnlyList<string> to, CancellationToken ct = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
            return Result.Error("The translation service is not configured.");

        // * one request for all languages: Azure takes the to parameter several times
        // * the key goes in a header and not in the url, so it never ends up in a log of the url
        var targets = string.Concat(to.Select(t => $"&to={Uri.EscapeDataString(t)}"));
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"translate?api-version=3.0&from={Uri.EscapeDataString(from)}{targets}&textType=html")
        {
            Content = JsonContent.Create(texts.Select(t => new TranslateText(t)).ToList()),
        };
        request.Headers.Add("Ocp-Apim-Subscription-Key", settings.ApiKey!.Trim());
        if (!string.IsNullOrWhiteSpace(settings.Region))
            request.Headers.Add("Ocp-Apim-Subscription-Region", settings.Region.Trim());

        try
        {
            using var response = await httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                // Azure says why in the body, eg 401000 "The request is not authorized", never the key itself
                Log.Warning("Azure Translator answered {StatusCode} for {From} to {To}: {TranslatorError}",
                    (int)response.StatusCode, from, string.Join(",", to), await ReadErrorMessageAsync(response, ct));
                return Result.Error($"The translation service answered {(int)response.StatusCode}.");
            }

            var items = await response.Content.ReadFromJsonAsync<List<TranslateResult>>(ct);
            if (items is null || items.Count != texts.Count)
                return Result.Error("The translation service sent an incomplete answer.");

            // every text has one translation per target language, found by its to field
            var translations = new Dictionary<string, IReadOnlyList<string>>();
            foreach (var language in to)
            {
                var translated = items
                    .Select(i => i.Translations?.FirstOrDefault(t => t.To == language))
                    .ToList();
                if (translated.Any(t => t is null))
                    return Result.Error("The translation service sent an incomplete answer.");

                translations[language] = translated.Select(t => t!.Text ?? string.Empty).ToList();
            }

            return Result.Success<IReadOnlyDictionary<string, IReadOnlyList<string>>>(translations);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            Log.Warning(ex, "Could not translate from {From} to {To} with Azure Translator", from, string.Join(",", to));
            return Result.Error("The translation service could not be reached.");
        }
    }

    // error.code and error.message of the Azure error body, cut so a weird body can't flood the log
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var error = document.RootElement.GetProperty("error");
            var code = error.TryGetProperty("code", out var c) ? c.ToString() : null;
            var message = error.TryGetProperty("message", out var m) ? m.GetString() : null;
            var text = $"{code}: {message}";
            return text.Length > 500 ? text[..500] : text;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "no error details";
        }
    }

    private sealed record TranslateText([property: JsonPropertyName("Text")] string Text);

    private sealed class TranslateResult
    {
        [JsonPropertyName("translations")]
        public List<Translation>? Translations { get; init; }
    }

    private sealed class Translation
    {
        [JsonPropertyName("text")]
        public string? Text { get; init; }

        [JsonPropertyName("to")]
        public string? To { get; init; }
    }
}
