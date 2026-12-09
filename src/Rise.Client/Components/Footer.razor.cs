using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Settings;
using Rise.Shared.SocialLinks;

namespace Rise.Client.Components;

public partial class Footer : LocalizedComponentBase
{
    private const string DefaultCin = "IT090036C2000U5607";

    [Inject]
    private ISiteSettingsService SiteSettingsService { get; set; } = null!;

    // the links of the content manager, social media part
    [Inject]
    private ISocialLinkService SocialLinkService { get; set; } = null!;

    private string _cin = DefaultCin;

    // empty while loading, when none were added and when they cannot be loaded, the footer then shows no socials
    private IReadOnlyList<SocialLinkDto.Index> _socialLinks = [];

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        await Task.WhenAll(LoadCinAsync(), LoadSocialLinksAsync());
    }

    private async Task LoadCinAsync()
    {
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

    private async Task LoadSocialLinksAsync()
    {
        try
        {
            var result = await SocialLinkService.GetIndexAsync();
            if (result.IsSuccess)
                _socialLinks = result.Value.Links;
        }
        catch
        {
            // ! the footer is on every page, an api that cannot be reached must not break it, it just shows no socials
        }
    }
}
