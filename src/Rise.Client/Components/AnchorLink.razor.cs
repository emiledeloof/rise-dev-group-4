using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Rise.Client.Components;

/// <summary>
/// in-page jump link, eg "See all rooms", scrolls smoothly to the section with the id after the #
/// </summary>
/// <example>
/// <code>
/// &lt;AnchorLink Href="rooms#all-rooms" Class="rooms-hero-link"&gt;See all rooms&lt;/AnchorLink&gt;
/// </code>
/// </example>
public partial class AnchorLink
{
    [Inject] public required IJSRuntime JS { get; set; }

    /// <summary>
    /// page and id of the section, eg rooms#all-rooms, the page part keeps the link right when it is opened in a new tab
    /// </summary>
    [Parameter, EditorRequired] public required string Href { get; set; }

    [Parameter] public string? Class { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    // id of the section, the part after the #
    private string Target => Href[(Href.IndexOf('#') + 1)..];

    // the section may only exist after an async load, then the click simply does nothing
    private async Task ScrollAsync() => await JS.InvokeVoidAsync("scrollToSection", Target);
}
