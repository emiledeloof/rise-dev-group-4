using System.Diagnostics.CodeAnalysis;
using Rise.Shared.Content;

namespace Rise.Client.Content;

/// <summary>
/// Scoped in-memory cache for page content, shared across all <see cref="ContentService"/> instances in the client session.
/// </summary>
public class ContentCache
{
    private readonly Dictionary<string, ContentDto.PageContent> _entries = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string pageKey, string language, [NotNullWhen(true)] out ContentDto.PageContent? content)
        => _entries.TryGetValue(CacheKey(pageKey, language), out content);

    public void Set(string pageKey, string language, ContentDto.PageContent content)
        => _entries[CacheKey(pageKey, language)] = content;

    public void InvalidatePage(string pageKey)
    {
        var prefix = $"{pageKey.Trim().ToLowerInvariant()}:";
        foreach (var key in _entries.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            _entries.Remove(key);
    }

    private static string CacheKey(string pageKey, string language)
        => $"{pageKey.Trim().ToLowerInvariant()}:{language.Trim().ToLowerInvariant()}";
}
