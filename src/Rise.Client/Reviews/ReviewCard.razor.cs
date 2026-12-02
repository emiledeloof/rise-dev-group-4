using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// card of one guest review, used on the landing page and the reviews page
/// </summary>
public partial class ReviewCard : LocalizedComponentBase
{
    private const int MaxStars = 5;

    /// <summary>
    /// the review to show
    /// </summary>
    [Parameter, EditorRequired] public required ReviewDto.Summary Review { get; set; }

    /// <summary>
    /// cuts long texts to a few lines, for the landing page, the reviews page shows the full text
    /// </summary>
    [Parameter] public bool Compact { get; set; }

    // same culture rule as the DateRangePicker, the browser culture follows the language of the site
    private static CultureInfo Culture =>
        OperatingSystem.IsBrowser() ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture;

    // eg "4 out of 5 stars", read by screen readers instead of the star characters
    private string StarsLabel => string.Format(CultureInfo.InvariantCulture, Text["StarsOutOfFive"], Review.Rating);

    // eg June 2026
    private string PublishedLabel => Review.PublishedAt.ToString("MMMM yyyy", Culture);

    // first letter of the name, shown when the author has no photo
    private string Initial => Review.AuthorName.Length > 0 ? Review.AuthorName[..1].ToUpper(Culture) : "?";

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
    }
}
