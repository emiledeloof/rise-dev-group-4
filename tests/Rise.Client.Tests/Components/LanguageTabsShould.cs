using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the language tabs around the translatable fields of the admin forms, see Components/LanguageTabs.razor
/// </summary>
public class LanguageTabsShould : BunitContext
{
    private readonly EditContext _form = new(new object());

    public LanguageTabsShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    // the tabs inside a form, each panel shows the code of its language, nl has a translation
    private IRenderedComponent<CascadingValue<EditContext>> RenderTabs()
        => Render<CascadingValue<EditContext>>(parameters => parameters
            .Add(p => p.Value, _form)
            .AddChildContent<LanguageTabs>(tabs => tabs
                .Add(p => p.ChildContent, language => $"<input id=\"field-{language}\" />")
                .Add(p => p.HasText, language => language == "nl")));

    [Fact]
    public void ShowEnglishFirstAndKeepEveryLanguageRendered()
    {
        var cut = RenderTabs();

        cut.Find("#language-panel-en").HasAttribute("hidden").ShouldBeFalse();
        cut.Find("#language-panel-nl").HasAttribute("hidden").ShouldBeTrue();
        cut.Find("#field-nl").ShouldNotBeNull();
    }

    [Fact]
    public void ShowThePanelOfTheTabTheAdminPicks()
    {
        var cut = RenderTabs();

        cut.Find("#language-tab-fr").Click();

        cut.Find("#language-panel-fr").HasAttribute("hidden").ShouldBeFalse();
        cut.Find("#language-panel-en").HasAttribute("hidden").ShouldBeTrue();
        cut.Find("#language-tab-fr").GetAttribute("aria-selected").ShouldBe("true");
    }

    [Fact]
    public void MarkOnlyTheLanguagesThatHaveAText()
    {
        var cut = RenderTabs();

        cut.FindAll("#language-tab-nl .language-tab-filled").Count.ShouldBe(1);
        cut.FindAll("#language-tab-fr .language-tab-filled").ShouldBeEmpty();
    }

    [Fact]
    public void GoBackToEnglishWhenTheFormHasAnError()
    {
        var cut = RenderTabs();
        cut.Find("#language-tab-de").Click();

        var messages = new ValidationMessageStore(_form);
        messages.Add(_form.Field("Name"), "Name is required.");
        cut.InvokeAsync(_form.NotifyValidationStateChanged);

        cut.Find("#language-panel-en").HasAttribute("hidden").ShouldBeFalse();
        cut.Find("#language-panel-de").HasAttribute("hidden").ShouldBeTrue();
    }
}
