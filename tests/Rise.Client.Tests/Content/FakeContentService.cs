using Ardalis.Result;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Tests.Content;

public class FakeContentService : IContentService
{
    public List<ContentDto.PageSummary> Pages { get; } =
    [
        new() { PageKey = "home", Title = "Home", PublicRoute = "/", IsLocalized = true },
        new() { PageKey = "estate", Title = "Estate", PublicRoute = "/estate", IsLocalized = true },
        new() { PageKey = "rooms", Title = "Rooms", PublicRoute = "/rooms", IsLocalized = true },
        new() { PageKey = "legal", Title = "Legal", PublicRoute = "/privacy", IsLocalized = false },
    ];

    /// <summary>
    /// entries answered per page and language, eg ["home:fr"], a page without entries answers an empty list
    /// </summary>
    public Dictionary<string, List<ContentDto.Entry>> Entries { get; } = [];

    /// <summary>every update that reached the fake</summary>
    public List<ContentRequest.UpdatePage> Updates { get; } = [];

    /// <summary>languages asked with GetPageAsync, in order</summary>
    public List<string> RequestedLanguages { get; } = [];

    /// <summary>makes GetPageAsync fail, like a server that is down when a page loads its content</summary>
    public bool FailPageContent { get; set; }

    public static ContentDto.Entry Image(string fieldKey, string value, bool isFallback = false, string? defaultValue = null, List<string>? followedBy = null) => new()
    {
        FieldKey = fieldKey,
        Type = ContentDto.ImageType,
        Label = fieldKey,
        Value = value,
        DefaultValue = defaultValue ?? value,
        IsFallback = isFallback,
        FollowedBy = followedBy ?? [],
    };

    public static ContentDto.Entry Text(string fieldKey, string value, bool isFallback = false, string? label = null) => new()
    {
        FieldKey = fieldKey,
        Type = ContentDto.TextType,
        Label = label ?? fieldKey,
        Value = value,
        DefaultValue = value,
        IsFallback = isFallback,
    };

    /// <summary>answer of every update instead of saving, eg the refusal of the server</summary>
    public Result<ContentDto.PageContent>? UpdateAnswer { get; set; }

    // true to answer the list of pages with an error
    public bool FailPages { get; set; }

    public Task<Result<ContentResponse.Pages>> GetPagesAsync(CancellationToken ctx = default)
        => Task.FromResult(FailPages
            ? Result<ContentResponse.Pages>.Error()
            : Result.Success(new ContentResponse.Pages { Items = Pages }));

    public Task<Result<ContentDto.PageContent>> GetPageAsync(
        string pageKey,
        string? language = Languages.Default,
        CancellationToken ctx = default)
    {
        var lang = language ?? Languages.Default;
        RequestedLanguages.Add(lang);

        var page = Pages.FirstOrDefault(p => p.PageKey == pageKey);
        if (page is null || FailPageContent)
            return Task.FromResult(Result<ContentDto.PageContent>.NotFound());

        return Task.FromResult(Result.Success(new ContentDto.PageContent
        {
            PageKey = page.PageKey,
            Title = page.Title,
            PublicRoute = page.PublicRoute,
            Language = lang,
            Entries = Entries.GetValueOrDefault($"{pageKey}:{lang}", []).ToList(),
        }));
    }

    public Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default)
    {
        Updates.Add(request);
        if (UpdateAnswer is not null)
            return Task.FromResult(UpdateAnswer);

        // * like the server, an empty value goes back to the fallback, here the default of the entry
        var key = $"{request.PageKey}:{request.Language}";
        var entries = Entries.GetValueOrDefault(key, []);
        foreach (var update in request.Entries)
        {
            var entry = entries.FirstOrDefault(e => e.FieldKey == update.FieldKey);
            if (entry is null)
                continue;
            var isEmpty = string.IsNullOrWhiteSpace(update.Value);
            entry.Value = isEmpty ? entry.DefaultValue : update.Value;
            entry.IsFallback = isEmpty;
        }

        return GetPageAsync(request.PageKey, request.Language, ctx);
    }

    public Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default)
        => GetPageAsync(request.PageKey, request.Language, ctx);

    public List<ContentRequest.Translate> Translations { get; } = [];

    /// <summary>
    /// the answer of TranslatePageAsync, by default the other languages
    /// </summary>
    public Result<IEnumerable<string>>? TranslateAnswer { get; set; }

    public Task<Result<IEnumerable<string>>> TranslatePageAsync(
        ContentRequest.Translate request,
        CancellationToken ctx = default)
    {
        Translations.Add(request);
        return Task.FromResult(TranslateAnswer
            ?? Result.Success<IEnumerable<string>>(Languages.Supported.Where(l => l != request.Language).ToList()));
    }
}
