using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Content;

/// <summary>
/// Client-side implementation of <see cref="IContentService"/> with in-memory caching per page and language.
/// </summary>
public class ContentService(HttpClient httpClient) : IContentService
{
    private const string Url = "/api/content";
    private readonly Dictionary<string, ContentDto.PageContent> _cache = new(StringComparer.OrdinalIgnoreCase);

    public async Task<Result<ContentResponse.Pages>> GetPagesAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<ContentResponse.Pages>(response, ctx);
    }

    public async Task<Result<ContentDto.PageContent>> GetPageAsync(
        string pageKey,
        string? language = Languages.Default,
        CancellationToken ctx = default)
    {
        var lang = string.IsNullOrWhiteSpace(language) ? Languages.Default : language.Trim().ToLowerInvariant();
        var cacheKey = CacheKey(pageKey, lang);

        if (_cache.TryGetValue(cacheKey, out var cached))
            return Result.Success(cached);

        var response = await httpClient.GetAsync($"{Url}/{Uri.EscapeDataString(pageKey)}?language={Uri.EscapeDataString(lang)}", ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        if (result.IsSuccess)
            _cache[cacheKey] = result.Value;

        return result;
    }

    public async Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.PageKey)}", request, ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        InvalidatePageCache(request.PageKey);
        if (result.IsSuccess)
            _cache[CacheKey(result.Value.PageKey, result.Value.Language)] = result.Value;

        return result;
    }

    public async Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.PageKey)}/reset", request, ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        InvalidatePageCache(request.PageKey);
        if (result.IsSuccess)
            _cache[CacheKey(result.Value.PageKey, result.Value.Language)] = result.Value;

        return result;
    }

    private void InvalidatePageCache(string pageKey)
    {
        var prefix = $"{pageKey.Trim().ToLowerInvariant()}:";
        foreach (var key in _cache.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            _cache.Remove(key);
    }

    private static string CacheKey(string pageKey, string language)
        => $"{pageKey.Trim().ToLowerInvariant()}:{language}";
}
