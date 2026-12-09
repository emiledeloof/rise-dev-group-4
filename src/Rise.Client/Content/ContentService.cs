using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Content;

/// <summary>
/// Client-side implementation of <see cref="IContentService"/> backed by a shared <see cref="ContentCache"/>.
/// </summary>
public class ContentService(HttpClient httpClient, ContentCache cache) : IContentService
{
    private const string Url = "/api/content";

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

        if (cache.TryGet(pageKey, lang, out var cached))
            return Result.Success(cached);

        var response = await httpClient.GetAsync($"{Url}/{Uri.EscapeDataString(pageKey)}?language={Uri.EscapeDataString(lang)}", ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        if (result.IsSuccess)
            cache.Set(pageKey, lang, result.Value);

        return result;
    }

    public async Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.PageKey)}", request, ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        cache.InvalidatePage(request.PageKey);
        if (result.IsSuccess)
            cache.Set(result.Value.PageKey, result.Value.Language, result.Value);

        return result;
    }

    public async Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.PageKey)}/reset", request, ctx);
        var result = await ResultReader.ReadAsync<ContentDto.PageContent>(response, ctx);

        cache.InvalidatePage(request.PageKey);
        if (result.IsSuccess)
            cache.Set(result.Value.PageKey, result.Value.Language, result.Value);

        return result;
    }

    public async Task<Result<IEnumerable<string>>> TranslatePageAsync(
        ContentRequest.Translate request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.PageKey)}/translate", request, ctx);
        var result = await ResultReader.ReadAsync<IEnumerable<string>>(response, ctx);

        // the other languages of the page changed
        cache.InvalidatePage(request.PageKey);
        return result;
    }
}
