using Microsoft.AspNetCore.Components;
using Rise.Shared.Common;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the shared <see cref="LanguageSwitcher"/> component
/// </summary>
public class LanguageSwitcherShould : BunitContext
{
    public LanguageSwitcherShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    [Fact]
    public void ShowEveryLanguageAndMarkTheSelectedOne()
    {
        var cut = Render<LanguageSwitcher>(p => p.Add(x => x.Selected, "fr"));

        cut.FindAll(".language-switcher-btn").Select(b => b.TextContent.Trim())
            .ShouldBe(Languages.Supported.Select(l => l.ToUpperInvariant()));
        var active = cut.Find(".language-switcher-btn.is-active");
        active.TextContent.Trim().ShouldBe("FR");
        active.GetAttribute("aria-pressed").ShouldBe("true");
    }

    [Fact]
    public void PassTheClickedLanguage()
    {
        string? selected = null;
        var cut = Render<LanguageSwitcher>(p => p
            .Add(x => x.Selected, "en")
            .Add(x => x.OnSelect, EventCallback.Factory.Create<string>(this, l => selected = l)));

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "DE").Click();

        selected.ShouldBe("de");
    }

    [Fact]
    public void BlockEveryLanguageAndTellWhyWhenDisabled()
    {
        var cut = Render<LanguageSwitcher>(p => p
            .Add(x => x.Disabled, true)
            .Add(x => x.DisabledTitle, "Save your changes first"));

        cut.FindAll(".language-switcher-btn").ShouldAllBe(b => b.HasAttribute("disabled") && b.GetAttribute("title") == "Save your changes first");
    }

    [Fact]
    public void ShowTheLanguageNameOnHover()
    {
        var cut = Render<LanguageSwitcher>();

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "NL").GetAttribute("title").ShouldBe(Languages.Names["nl"]);
    }
}
