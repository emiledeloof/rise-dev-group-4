using Microsoft.AspNetCore.Components;

namespace Rise.Client.Components;

/// <summary>
/// standard browser tab title, eg "Our rooms | Stazzu La Vigna di Maria" or "Rates | Admin – Stazzu La Vigna di Maria"
/// </summary>
/// <example>
/// <code>
/// &lt;AppPageTitle Title="@Text["Contact"]" /&gt;
/// &lt;AppPageTitle Admin="true" Title="Rates" /&gt;
/// &lt;AppPageTitle /&gt; on the home, only the name of the site
/// </code>
/// </example>
public partial class AppPageTitle
{
    public const string SiteName = "Stazzu La Vigna di Maria";

    /// <summary>
    /// name of the page, localized on the guest pages, empty gives only the name of the site
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// true on the pages of the admin part, adds "Admin" so the tab is not mixed up with the site
    /// </summary>
    [Parameter] public bool Admin { get; set; }

    public static string Format(string? title, bool admin) =>
        string.IsNullOrWhiteSpace(title) ? SiteName : $"{title} | {(admin ? "Admin – " : "")}{SiteName}";
}
