using System.Net;
using System.Text.RegularExpressions;

namespace Rise.Services.Email;

/// <summary>
/// prepares the subject and body of an email template for machine translation and checks the result,
/// so the placeholders like {GuestName} come back unchanged
/// </summary>
public static partial class EmailTranslationText
{
    [GeneratedRegex(@"\{[A-Za-z]+\}")]
    private static partial Regex PlaceholderRegex();

    // a tag or comment, its attributes (eg href="{PaymentLink}") are not translated and stay as they are
    [GeneratedRegex(@"<!--.*?-->|<[^>]*>", RegexOptions.Singleline)]
    private static partial Regex TagRegex();

    // the translator keeps the span, but may add spaces around the placeholder or switch the quotes
    [GeneratedRegex(@"<span\s+class\s*=\s*[""']notranslate[""']\s*>\s*(\{[A-Za-z]+\})\s*</span>", RegexOptions.IgnoreCase)]
    private static partial Regex ProtectedPlaceholderRegex();

    [GeneratedRegex(@"(<html\b[^>]*?\blang\s*=\s*[""'])[^""']*([""'])", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlLangRegex();

    /// <summary>
    /// the html body with every placeholder in the text wrapped in a notranslate span
    /// </summary>
    public static string ProtectBody(string body)
    {
        var tags = TagRegex().Matches(body);
        var result = new System.Text.StringBuilder(body.Length);
        var position = 0;
        foreach (Match tag in tags)
        {
            result.Append(ProtectText(body[position..tag.Index]));
            result.Append(tag.Value);
            position = tag.Index + tag.Length;
        }
        result.Append(ProtectText(body[position..]));
        return result.ToString();
    }

    /// <summary>
    /// the plain text subject as html, with its placeholders wrapped in a notranslate span
    /// </summary>
    public static string ProtectSubject(string subject) => ProtectText(WebUtility.HtmlEncode(subject));

    /// <summary>
    /// the translated body without the notranslate spans, the html lang set to the target language
    /// </summary>
    public static string RestoreBody(string translated, string language)
        => HtmlLangRegex().Replace(Unwrap(translated), $"${{1}}{language}$2");

    /// <summary>
    /// the translated subject back as plain text
    /// </summary>
    public static string RestoreSubject(string translated) => WebUtility.HtmlDecode(Unwrap(translated)).Trim();

    /// <summary>
    /// placeholders of the source that the translation lost, empty when all are there
    /// </summary>
    public static IReadOnlyList<string> MissingPlaceholders(string source, string translated)
    {
        var kept = Placeholders(translated);
        return Placeholders(source).Where(p => !kept.Contains(p)).ToList();
    }

    private static HashSet<string> Placeholders(string text)
        => PlaceholderRegex().Matches(text).Select(m => m.Value).ToHashSet();

    private static string ProtectText(string text)
        => PlaceholderRegex().Replace(text, m => $"<span class=\"notranslate\">{m.Value}</span>");

    private static string Unwrap(string text) => ProtectedPlaceholderRegex().Replace(text, "$1");
}
