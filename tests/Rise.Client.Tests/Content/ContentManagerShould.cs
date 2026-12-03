using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Content;
using Rise.Shared.Common;
using Rise.Shared.Content;
using Shouldly;

namespace Rise.Client.Tests.Content;

public class ContentManagerShould : BunitContext
{
    private readonly FakeContentService _contentService = new();

    public ContentManagerShould()
    {
        Services.AddSingleton<IContentService>(_contentService);
    }

    [Fact]
    public void RenderPageTabsAndLanguageSwitcher()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab").Select(t => t.TextContent.Trim()).ShouldBe(["Home", "Estate", "Legal"]);
        cut.FindAll(".language-switcher-btn").Select(b => b.TextContent.Trim())
            .ShouldBe(Languages.Supported.Select(l => l.ToUpperInvariant()));
        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("EN");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Home — English");
    }

    [Fact]
    public void HideLanguageSwitcherForSharedPagesLikeLegal()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Legal").Click();

        cut.FindAll(".language-switcher-btn").ShouldBeEmpty();
        cut.Find(".cm-shared-tag").TextContent.Trim().ShouldBe("Shared across all languages");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Legal — All languages");
    }

    [Fact]
    public void SwitchPageTabs()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab")[1].Click();

        cut.Find(".cm-tab.is-active").TextContent.Trim().ShouldBe("Estate");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Estate — English");
    }

    [Fact]
    public void SwitchLanguage()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "FR").Click();

        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("FR");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Home — French");
    }

    [Fact]
    public void ShowAnInlineAlertWhenThePagesCouldNotBeLoaded()
    {
        _contentService.FailPages = true;

        var cut = Render<ContentManager>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent.ShouldBe("Could not load editable pages.");
        cut.FindAll(".cm-tab").ShouldBeEmpty();
    }
}
