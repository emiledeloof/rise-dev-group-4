using Rise.Client.Common;

namespace Rise.Client.Search;

/// <summary>
/// stay search page, first step of a booking
/// the form and the navigation to the results page live in the SearchBar component
/// </summary>
public partial class Index : LocalizedComponentBase
{
    /// <summary>
    /// loads the texts of the current language, without it the page shows the raw keys
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
    }
}
