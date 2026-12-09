using Rise.Domain.Common;

namespace Rise.Services.Translation;

public static class TextTranslatorExtensions
{
    public const string UnavailableMessage = "The translation service is unavailable, no text was changed. Please try again later.";

    /// <summary>
    /// the texts translated into every supported language except the source one (target language → texts in the same order),
    /// an error as soon as one language fails, so the caller can save all or nothing
    /// </summary>
    public static async Task<Result<IReadOnlyDictionary<string, IReadOnlyList<string>>>> TranslateIntoOtherLanguagesAsync(
        this ITextTranslator translator, IReadOnlyList<string> texts, string source, CancellationToken ct = default)
    {
        var translations = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var target in Language.Supported.Where(l => l != source))
        {
            var result = await translator.TranslateHtmlAsync(texts, source, target, ct);
            if (!result.IsSuccess)
                return Result.Error(UnavailableMessage);

            translations[target] = result.Value;
        }

        return Result.Success<IReadOnlyDictionary<string, IReadOnlyList<string>>>(translations);
    }
}
