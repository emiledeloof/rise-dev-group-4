using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Services.Content;

/// <summary>
/// Manages editable page texts and image references per language, with automatic fallback to English/defaults.
/// </summary>
public class ContentService(ApplicationDbContext dbContext) : IContentService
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

        var stored = await dbContext.ContentEntries
            .AsNoTracking()
            .Where(x => !x.IsDeleted
                && x.PageKey == page.PageKey
                && (x.Language == requestedLang || x.Language == Languages.Default))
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

    private static string NormalizeOrDefault(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return Languages.Default;

        var normalized = language.Trim().ToLowerInvariant();
        return Languages.IsSupported(normalized) ? normalized : Languages.Default;
    }
}
