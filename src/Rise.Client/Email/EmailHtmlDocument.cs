using System.Text.RegularExpressions;

namespace Rise.Client.Email;

/// <summary>
/// The templates are full html documents, the visual editor only edits what is inside the body.
/// These helpers keep the doctype, head and body attributes (inline styles) untouched.
/// </summary>
public static partial class EmailHtmlDocument
{
    [GeneratedRegex(@"<body\b[^>]*>(?<content>.*)</body\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BodyRegex();

    /// <summary>
    /// Returns the content of the body, or the whole html when it has no body tag.
    /// </summary>
    public static string GetBody(string? html)
    {
        html ??= string.Empty;
        var match = BodyRegex().Match(html);
        return match.Success ? match.Groups["content"].Value : html;
    }

    /// <summary>
    /// Replaces the content of the body, or the whole html when it has no body tag.
    /// </summary>
    public static string SetBody(string? html, string? body)
    {
        html ??= string.Empty;
        body ??= string.Empty;
        var match = BodyRegex().Match(html);
        if (!match.Success)
            return body;

        var content = match.Groups["content"];
        return string.Concat(html.AsSpan(0, content.Index), body, html.AsSpan(content.Index + content.Length));
    }
}
