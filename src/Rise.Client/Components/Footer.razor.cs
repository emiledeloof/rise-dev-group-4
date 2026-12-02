using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Settings;

namespace Rise.Client.Components;

public partial class Footer : LocalizedComponentBase
{
    private const string DefaultCin = "IT090036C2000U5607";

    [Inject]
    private ISiteSettingsService SiteSettingsService { get; set; } = null!;

    private string _cin = DefaultCin;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();

        try
        {
            var result = await SiteSettingsService.GetAsync();
            if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.Value.Cin))
                _cin = result.Value.Cin;
        }
        catch
        {
            // Keep the default CIN fallback if the settings endpoint cannot be reached.
        }
    }
}
