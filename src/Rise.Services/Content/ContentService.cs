using System.Net;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Persistence;
using Rise.Persistence.Seeding;
using Rise.Services.Translation;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Services.Content;

/// <summary>
/// Manages editable page texts and image references per language, with automatic fallback to English/defaults.
/// </summary>
public class ContentService(ApplicationDbContext dbContext, ITextTranslator translator) : IContentService
{
    public Task<Result<ContentResponse.Pages>> GetPagesAsync(CancellationToken ctx = default)
    {
        var items = DefaultContentEntries.Pages
            .Select(p => new ContentDto.PageSummary
            {
                PageKey = p.PageKey,
                Title = p.Title,
                PublicRoute = p.PublicRoute,
                IsLocalized = p.IsLocalized,
            })
            .ToList();

        return Task.FromResult(Result.Success(new ContentResponse.Pages { Items = items }));
    }

    public async Task<Result<ContentDto.PageContent>> GetPageAsync(
        string pageKey,
        string? language = Languages.Default,
        CancellationToken ctx = default)
    {
        var page = DefaultContentEntries.FindPage(pageKey);
        if (page is null)
            return Result.NotFound($"Content page '{pageKey}' was not found.");

        var requestedLang = page.IsLocalized ? NormalizeOrDefault(language) : Languages.Default;
        var definitions = DefaultContentEntries.FieldsForPage(page.PageKey);

        // * in English every language is read, to tell which ones follow the English value
        var readAllLanguages = page.IsLocalized && requestedLang == Languages.Default;
        var stored = await dbContext.ContentEntries
            .AsNoTracking()
            .Where(x => !x.IsDeleted
                && x.PageKey == page.PageKey
                && (readAllLanguages || x.Language == requestedLang || x.Language == Languages.Default))
            .ToListAsync(ctx);

        var entries = definitions.Select(def =>
        {
            var localized = stored.FirstOrDefault(x =>
                x.FieldKey == def.FieldKey && x.Language == requestedLang && !string.IsNullOrWhiteSpace(x.Value));
            var defaultEntry = stored.FirstOrDefault(x =>
                x.FieldKey == def.FieldKey && x.Language == Languages.Default && !string.IsNullOrWhiteSpace(x.Value));

            var isFallback = localized is null;
            var value = localized?.Value ?? defaultEntry?.Value ?? def.DefaultValue;

            return new ContentDto.Entry
            {
                FieldKey = def.FieldKey,
                Type = def.Type.ToString(),
                Label = def.Label,
                Value = value,
                DefaultValue = def.DefaultValue,
                IsFallback = isFallback,
                FollowedBy = readAllLanguages
                    ? Languages.Supported
                        .Where(l => l != Languages.Default && !stored.Any(x =>
                            x.FieldKey == def.FieldKey && x.Language == l && !string.IsNullOrWhiteSpace(x.Value)))
                        .ToList()
                    : [],
            };
        }).ToList();

        return Result.Success(new ContentDto.PageContent
        {
            PageKey = page.PageKey,
            Title = page.Title,
            PublicRoute = page.PublicRoute,
            Language = requestedLang,
            IsLocalized = page.IsLocalized,
            Entries = entries,
        });
    }

    public async Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default)
    {
        var page = DefaultContentEntries.FindPage(request.PageKey);
        if (page is null)
            return Result.NotFound($"Content page '{request.PageKey}' was not found.");

        var normalizedLang = page.IsLocalized ? request.Language.Trim().ToLowerInvariant() : Languages.Default;
        if (!Languages.IsSupported(normalizedLang))
            return Result.Invalid(new ValidationError(nameof(request.Language), $"Unsupported language '{request.Language}'."));

        var seenFieldKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missingTexts = new List<ValidationError>();
        foreach (var item in request.Entries)
        {
            var def = DefaultContentEntries.FindField(page.PageKey, item.FieldKey);
            if (def is null)
            {
                return Result.Invalid(new ValidationError(
                    nameof(request.Entries),
                    $"Unknown field '{item.FieldKey}' on page '{page.PageKey}'."));
            }

            if (!seenFieldKeys.Add(def.FieldKey))
            {
                return Result.Invalid(new ValidationError(
                    nameof(request.Entries),
                    $"Duplicate field '{def.FieldKey}' on page '{page.PageKey}'."));
            }

            // * a text is required in every language, an empty image goes back to the English or the default one
            if (def.Type == ContentType.Text && string.IsNullOrWhiteSpace(item.Value))
                missingTexts.Add(new ValidationError(def.FieldKey, $"{def.Label} is required."));
        }

        // ! nothing is saved, not even the valid fields of the same request
        if (missingTexts.Count > 0)
            return Result.Invalid(missingTexts);

        var existing = await dbContext.ContentEntries
            .Where(x => !x.IsDeleted && x.PageKey == page.PageKey && x.Language == normalizedLang)
            .ToListAsync(ctx);

        if (request.EnglishOnly && normalizedLang == Languages.Default && page.IsLocalized)
            await KeepTheOldValueInTheFollowingLanguagesAsync(page.PageKey, request.Entries, existing, ctx);

        foreach (var item in request.Entries)
        {
            var def = DefaultContentEntries.FindField(page.PageKey, item.FieldKey)!;
            var entry = existing.FirstOrDefault(x => x.FieldKey == def.FieldKey);
            var cleanedValue = item.Value?.Trim() ?? string.Empty;

            if (entry is null)
            {
                // Skip inserting empty translations for non-default languages so fallback remains active
                if (normalizedLang != Languages.Default && string.IsNullOrEmpty(cleanedValue))
                    continue;

                var newValue = normalizedLang == Languages.Default && string.IsNullOrEmpty(cleanedValue)
                    ? def.DefaultValue
                    : cleanedValue;

                dbContext.ContentEntries.Add(new ContentEntry(
                    page.PageKey,
                    def.FieldKey,
                    normalizedLang,
                    def.Type,
                    newValue));
            }
            else
            {
                if (normalizedLang != Languages.Default && string.IsNullOrEmpty(cleanedValue))
                {
                    dbContext.ContentEntries.Remove(entry);
                }
                else
                {
                    var updatedValue = normalizedLang == Languages.Default && string.IsNullOrEmpty(cleanedValue)
                        ? def.DefaultValue
                        : cleanedValue;
                    entry.UpdateValue(updatedValue);
                }
            }
        }

        await dbContext.SaveChangesAsync(ctx);
        Log.Information("Updated content for page {PageKey} ({Language})", page.PageKey, normalizedLang);

        return await GetPageAsync(page.PageKey, normalizedLang, ctx);
    }

    public async Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default)
    {
        var page = DefaultContentEntries.FindPage(request.PageKey);
        if (page is null)
            return Result.NotFound($"Content page '{request.PageKey}' was not found.");

        var normalizedLang = page.IsLocalized ? request.Language.Trim().ToLowerInvariant() : Languages.Default;
        if (!Languages.IsSupported(normalizedLang))
            return Result.Invalid(new ValidationError(nameof(request.Language), $"Unsupported language '{request.Language}'."));

        var existing = await dbContext.ContentEntries
            .Where(x => !x.IsDeleted && x.PageKey == page.PageKey && x.Language == normalizedLang)
            .ToListAsync(ctx);

        if (normalizedLang == Languages.Default)
        {
            var definitions = DefaultContentEntries.FieldsForPage(page.PageKey);
            foreach (var def in definitions)
            {
                var entry = existing.FirstOrDefault(x => x.FieldKey == def.FieldKey);
                if (entry is null)
                {
                    dbContext.ContentEntries.Add(new ContentEntry(
                        page.PageKey,
                        def.FieldKey,
                        normalizedLang,
                        def.Type,
                        def.DefaultValue));
                }
                else
                {
                    entry.UpdateValue(def.DefaultValue);
                }
            }
        }
        else if (existing.Count > 0)
        {
            dbContext.ContentEntries.RemoveRange(existing);
        }

        await dbContext.SaveChangesAsync(ctx);
        Log.Information("Reset content for page {PageKey} ({Language})", page.PageKey, normalizedLang);

        return await GetPageAsync(page.PageKey, normalizedLang, ctx);
    }

    public async Task<Result<IEnumerable<string>>> TranslatePageAsync(
        ContentRequest.Translate request,
        CancellationToken ctx = default)
    {
        var page = DefaultContentEntries.FindPage(request.PageKey);
        if (page is null)
            return Result.NotFound($"Content page '{request.PageKey}' was not found.");

        if (!page.IsLocalized)
            return Result.Invalid(new ValidationError(nameof(request.PageKey), $"The {page.Title} page is the same in every language."));

        var source = request.Language?.Trim().ToLowerInvariant();
        if (source is null || !Languages.IsSupported(source))
            return Result.Invalid(new ValidationError(nameof(request.Language), $"Unsupported language '{request.Language}'."));

        var current = await GetPageAsync(page.PageKey, source, ctx);
        // ! a fallback shows the English text, translating it as if it were this language would be wrong,
        // so only the texts of its own are translated, the other languages keep theirs for the rest
        var texts = current.Value.Entries
            .Where(e => e.Type == nameof(ContentType.Text) && (source == Languages.Default || !e.IsFallback))
            .ToList();
        if (texts.Count == 0)
            return Result.Invalid(new ValidationError(nameof(request.Language), $"The {Languages.Names[source]} page has no texts of its own yet, save one before translating."));

        // * only the chosen texts, eg the ones just saved, the other texts of the other languages stay as they are
        if (request.FieldKeys is { Count: > 0 } chosen)
        {
            texts = texts.Where(e => chosen.Contains(e.FieldKey, StringComparer.OrdinalIgnoreCase)).ToList();
            if (texts.Count == 0)
                return Result.Invalid(new ValidationError(nameof(request.FieldKeys), "None of the chosen texts can be translated."));
        }

        // the texts are plain text, the translator expects html
        var translated = await translator.TranslateIntoOtherLanguagesAsync(
            texts.Select(e => WebUtility.HtmlEncode(e.Value)).ToList(), source, ctx);
        if (!translated.IsSuccess)
            return Result.Error(translated.Errors.First());

        // ! every language is translated before anything is saved, so a failure never leaves a half translated page
        var values = translated.Value.ToDictionary(
            t => t.Key,
            t => t.Value.Select(v => WebUtility.HtmlDecode(v).Trim()).ToList());
        var empty = values.FirstOrDefault(v => v.Value.Count != texts.Count || v.Value.Any(string.IsNullOrWhiteSpace));
        if (empty.Key is not null)
            return Result.Error($"The {Languages.Names[empty.Key]} translation came back empty, no text was changed.");

        var targets = values.Keys.ToList();
        var fieldKeys = texts.Select(e => e.FieldKey).ToList();
        var existing = await dbContext.ContentEntries
            .Where(x => !x.IsDeleted && x.PageKey == page.PageKey && targets.Contains(x.Language) && fieldKeys.Contains(x.FieldKey))
            .ToListAsync(ctx);

        foreach (var (language, translations) in values)
        {
            for (var i = 0; i < texts.Count; i++)
            {
                var entry = existing.FirstOrDefault(x => x.Language == language && x.FieldKey == texts[i].FieldKey);
                if (entry is null)
                    dbContext.ContentEntries.Add(new ContentEntry(page.PageKey, texts[i].FieldKey, language, ContentType.Text, translations[i]));
                else
                    entry.UpdateValue(translations[i]);
            }
        }

        await dbContext.SaveChangesAsync(ctx);
        Log.Information("Content page {PageKey} translated from {Language} into {Targets}.", page.PageKey, source, targets);

        return Result.Success<IEnumerable<string>>(targets);
    }

    /// <summary>
    /// a change of English for English only: each language that shows the English value of a changed field
    /// gets the old English value as its own, so the guests of that language keep seeing it
    /// </summary>
    private async Task KeepTheOldValueInTheFollowingLanguagesAsync(
        string pageKey,
        IEnumerable<ContentRequest.UpdateEntry> items,
        List<ContentEntry> english,
        CancellationToken ctx)
    {
        var changes = items
            .Select(item => (Def: DefaultContentEntries.FindField(pageKey, item.FieldKey)!, NewValue: item.Value?.Trim() ?? string.Empty))
            .Select(c => (c.Def, c.NewValue, OldValue: english.FirstOrDefault(x => x.FieldKey == c.Def.FieldKey && x.Value != string.Empty)?.Value ?? c.Def.DefaultValue))
            // an empty English value goes back to the default, the same value changes nothing
            .Where(c => (c.NewValue == string.Empty ? c.Def.DefaultValue : c.NewValue) != c.OldValue)
            .ToList();
        if (changes.Count == 0)
            return;

        var fieldKeys = changes.Select(c => c.Def.FieldKey).ToList();
        var ownValues = await dbContext.ContentEntries
            .Where(x => !x.IsDeleted && x.PageKey == pageKey && x.Language != Languages.Default
                && fieldKeys.Contains(x.FieldKey) && x.Value != string.Empty)
            .Select(x => new { x.FieldKey, x.Language })
            .ToListAsync(ctx);

        foreach (var (def, _, oldValue) in changes)
        {
            foreach (var language in Languages.Supported.Where(l => l != Languages.Default))
            {
                if (ownValues.Any(x => x.FieldKey == def.FieldKey && x.Language == language))
                    continue;

                dbContext.ContentEntries.Add(new ContentEntry(pageKey, def.FieldKey, language, def.Type, oldValue));
            }
        }
    }

    private static string NormalizeOrDefault(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return Languages.Default;

        var normalized = language.Trim().ToLowerInvariant();
        return Languages.IsSupported(normalized) ? normalized : Languages.Default;
    }
}
