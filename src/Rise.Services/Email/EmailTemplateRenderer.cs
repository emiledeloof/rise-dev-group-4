using System.Net;
using System.Text.RegularExpressions;

namespace Rise.Services.Email;

/// <summary>
/// Fills the placeholders of an email template, eg {GuestName}. Placeholders without a value stay as they are.
/// </summary>
public static partial class EmailTemplateRenderer
{
    // one pass over the template, so a placeholder inside a value (eg a guest named "{CheckIn}") is not filled
    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Placeholder();

    /// <param name="template">HTML of the template</param>
    /// <param name="text">values that are HTML encoded, everything the guest can type goes here</param>
    /// <param name="html">values that are already HTML, eg a list of rooms, encode their content first</param>
    public static string Body(string template, IReadOnlyDictionary<string, string> text, IReadOnlyDictionary<string, string> html)
        => Placeholder().Replace(template, match =>
            html.TryGetValue(match.Value, out var raw) ? raw
            : text.TryGetValue(match.Value, out var value) ? WebUtility.HtmlEncode(value)
            : match.Value);

    /// <summary>
    /// A subject is plain text, so nothing is encoded, and one line, so a line break can't add a header to the email.
    /// </summary>
    public static string Subject(string template, IReadOnlyDictionary<string, string> text)
        => Placeholder().Replace(template, match => text.GetValueOrDefault(match.Value, match.Value))
            .Replace('\r', ' ')
            .Replace('\n', ' ');

    /// <summary>
    /// HTML list of the items, encoded.
    /// </summary>
    public static string List(IEnumerable<string> items)
        => $"<ul>{string.Concat(items.Select(x => $"<li>{WebUtility.HtmlEncode(x)}</li>"))}</ul>";
}
