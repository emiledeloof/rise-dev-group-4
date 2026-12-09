using Microsoft.AspNetCore.Components;
using Radzen;
using Rise.Client.Common;
using Rise.Client.Components;
using Shouldly;

namespace Rise.Client.Layout;

/// <summary>
/// bUnit tests for <see cref="MainLayout"/> verifying header, footer, and mobile bottom navigation integration.
/// </summary>
public class MainLayoutShould : BunitContext
{
    public MainLayoutShould()
    {
        ComponentFactories.AddStub<LanguageSelector>();
        // the layout hosts the radzen dialogs
        Services.AddRadzenComponents();
        // and the toast host
        Services.AddSingleton(new ToastService());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void RenderNavBarBodyFooterAndMobileBottomNav()
    {
        var cut = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(b => b.AddContent(0, "guest page content"))));

        cut.Find("header nav.site-navbar");
        cut.Find("main.site-main").TextContent.ShouldContain("guest page content");
        cut.Find("footer.site-footer");
        cut.Find("nav.mobile-bottom-nav");
    }
}
