using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Guests;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the <see cref="PhoneField"/> of the guest form, country code dropdown + number
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class PhoneFieldShould : BunitContext
{
    private readonly GuestRequest.Create _guest = new();
    private readonly SwitchingTextProvider _texts = new();

    public PhoneFieldShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IAppTextProvider>(_texts);
    }

    // the field inside an EditForm, like on the guest page, bound to the phone of _guest
    private IRenderedComponent<EditForm> RenderField() =>
        Render<EditForm>(form => form
            .Add(f => f.Model, _guest)
            .Add<PhoneField, EditContext>(f => f.ChildContent, _ => field => field
                .Add(p => p.Value, _guest.PhoneNumber)
                .Add(p => p.ValueChanged, value => _guest.PhoneNumber = value)
                .Add(p => p.ValueExpression, () => _guest.PhoneNumber)));

    [Theory]
    [InlineData("+32", "0470 12 34 56", "+32 470 12 34 56")]
    [InlineData("+33", "6 12 34 56 78", "+33 6 12 34 56 78")]
    [InlineData("+39", "06 1234 5678", "+39 06 1234 5678")]
    [InlineData("", "+1 868 123 4567", "+1 868 123 4567")]
    [InlineData("+32", "  ", "")]
    public void PutTheCodeAndTheNumberTogether(string dial, string national, string expected)
    {
        // the 0 of the national format goes, except in Italy where it belongs to the number
        PhoneField.Combine(dial, national).ShouldBe(expected);
    }

    [Theory]
    [InlineData("+32 470 12 34 56", "+32", "470 12 34 56")]
    [InlineData("+352 621 123 456", "+352", "621 123 456")]
    [InlineData("+3247012345", "+32", "47012345")]
    [InlineData("+380 44 123 4567", "", "+380 44 123 4567")]
    [InlineData("0470 12 34 56", "", "0470 12 34 56")]
    public void SplitANumberInCodeAndNumber(string phone, string dial, string national)
    {
        // +352 is Luxembourg, not +35, and a code not in the list stays in the number with "other"
        PhoneField.Split(phone).ShouldBe((dial, national));
    }

    [Fact]
    public void StartWithTheCodeOfTheSiteLanguage()
    {
        // act, the tests run in English, +32 like the placeholder
        var cut = RenderField();

        // assert
        cut.Find("select").GetAttribute("value").ShouldBe("+32");
    }

    [Fact]
    public void WriteTheChosenCodeAndTheNumberInTheValue()
    {
        // arrange
        var cut = RenderField();

        // act, a French mobile number typed the French way
        cut.Find("select").Change("+33");
        cut.Find("input").Change("06 12 34 56 78");

        // assert
        _guest.PhoneNumber.ShouldBe("+33 6 12 34 56 78");
    }

    [Fact]
    public void TakeTheCodeOfAFullNumberTypedInTheField()
    {
        // arrange, eg the browser fills in the whole number
        var cut = RenderField();

        // act
        cut.Find("input").Change("+49 151 23456789");

        // assert, the dropdown follows the number
        _guest.PhoneNumber.ShouldBe("+49 151 23456789");
        cut.Find("select").GetAttribute("value").ShouldBe("+49");
        cut.Find("input").GetAttribute("value").ShouldBe("151 23456789");
    }

    [Fact]
    public void ShowANumberEnteredBeforeSplitInCodeAndNumber()
    {
        // arrange, back from the overview with the details of the draft
        _guest.PhoneNumber = "+352 621 123 456";

        // act
        var cut = RenderField();

        // assert
        cut.Find("select").GetAttribute("value").ShouldBe("+352");
        cut.Find("input").GetAttribute("value").ShouldBe("621 123 456");
    }

    [Fact]
    public void FollowTheNewLanguageWhileNothingIsTyped()
    {
        // arrange, the form opens in English
        var cut = RenderField();

        // act, the guest switches to French
        _texts.SwitchToFrench();

        // assert
        cut.WaitForAssertion(() => cut.Find("select").GetAttribute("value").ShouldBe("+33"));
    }

    [Fact]
    public void KeepTheCodeOfATypedNumberWhenTheLanguageChanges()
    {
        // arrange, a Belgian number typed in English
        var cut = RenderField();
        cut.Find("input").Change("0470 12 34 56");

        // act
        _texts.SwitchToFrench();

        // assert, the number and its code do not change
        cut.WaitForAssertion(() => _texts.Loads.ShouldBe(2));
        cut.Find("select").GetAttribute("value").ShouldBe("+32");
        _guest.PhoneNumber.ShouldBe("+32 470 12 34 56");
    }

    [Fact]
    public void KeepAChosenCodeWhenTheLanguageChanges()
    {
        // arrange
        var cut = RenderField();
        cut.Find("select").Change("+31");

        // act
        _texts.SwitchToFrench();

        // assert
        cut.WaitForAssertion(() => _texts.Loads.ShouldBe(2));
        cut.Find("select").GetAttribute("value").ShouldBe("+31");
    }

    [Fact]
    public void OfferOtherForACodeNotInTheList()
    {
        // act
        var cut = RenderField();

        // assert, the last choice is empty so the guest can type his own code
        var options = cut.FindAll("option");
        options[^1].GetAttribute("value").ShouldBe("");
        options[^1].TextContent.ShouldBe("Other (+…)");
        options.Count.ShouldBe(PhoneField.Prefixes.Count + 1);
    }
}

/// <summary>
/// English texts, then French phone code after <see cref="SwitchToFrench"/>, like the language picker of the footer
/// </summary>
internal sealed class SwitchingTextProvider : IAppTextProvider
{
    private readonly TestAppTextProvider _english = new();
    private bool _french;

    public event EventHandler? LanguageChanged;

    /// <summary>nb of times a component loaded its texts</summary>
    public int Loads { get; private set; }

    public void SwitchToFrench()
    {
        _french = true;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task<string> GetCurrentLanguageAsync() => Task.FromResult(_french ? "fr" : "en");

    public async Task<AppText> GetTextAsync(ComponentBase component)
    {
        Loads++;
        var text = await _english.GetTextAsync(component);
        if (_french)
        {
            typeof(AppText)
                .GetField("DefaultPhonePrefix", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(text, "+33");
        }

        return text;
    }
}
