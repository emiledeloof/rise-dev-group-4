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
    /// the html texts translated from one language into another, in the same order, an error when the service can't be reached
    /// markup and elements with class="notranslate" stay as they are
    /// </summary>
    Task<Result<IReadOnlyList<string>>> TranslateHtmlAsync(
        IReadOnlyList<string> texts, string from, string to, CancellationToken ct = default);
}

/// <summary>
/// Azure AI Translator v3 over http, see https://learn.microsoft.com/azure/ai-services/translator/text-translation/reference/v3/translate
/// </summary>
public class AzureTextTranslator(HttpClient httpClient, IOptions<AzureTranslatorOptions> options) : ITextTranslator
{
    public async Task<Result<IReadOnlyList<string>>> TranslateHtmlAsync(
        IReadOnlyList<string> texts, string from, string to, CancellationToken ct = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
            return Result.Error("The translation service is not configured.");

        // * the key goes in a header and not in the url, so it never ends up in a log of the url
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"translate?api-version=3.0&from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}&textType=html")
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
                    (int)response.StatusCode, from, to, await ReadErrorMessageAsync(response, ct));
                return Result.Error($"The translation service answered {(int)response.StatusCode}.");
            }

            var items = await response.Content.ReadFromJsonAsync<List<TranslateResult>>(ct);
            if (items is null || items.Count != texts.Count || items.Any(i => i.Translations is not [_, ..]))
                return Result.Error("The translation service sent an incomplete answer.");

            return Result.Success<IReadOnlyList<string>>(items.Select(i => i.Translations![0].Text ?? string.Empty).ToList());
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            Log.Warning(ex, "Could not translate from {From} to {To} with Azure Translator", from, to);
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
    }
}
