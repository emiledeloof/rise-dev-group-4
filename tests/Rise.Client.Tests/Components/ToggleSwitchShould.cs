using Microsoft.AspNetCore.Components;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the shared <see cref="ToggleSwitch"/> component
/// </summary>
public class ToggleSwitchShould : BunitContext
{
    public ToggleSwitchShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenderTheCheckedState(bool isChecked)
    {
        var cut = Render<ToggleSwitch>(p => p
            .Add(s => s.Checked, isChecked)
            .Add(s => s.Label, "Deactivate Breakfast"));

        var input = cut.Find(".toggle-switch input[role='switch']");
        input.HasAttribute("checked").ShouldBe(isChecked);
        input.GetAttribute("aria-label").ShouldBe("Deactivate Breakfast");
    }

    [Fact]
    public void CallCheckedChangedWithTheNewValue()
    {
        bool? received = null;
        var cut = Render<ToggleSwitch>(p => p
            .Add(s => s.Checked, false)
            .Add(s => s.CheckedChanged, (bool v) => received = v));

        cut.Find("input").Change(true);

        received.ShouldBe(true);
    }

    [Fact]
    public void BeDisabledWhileTheChangeIsPending()
    {
        var pending = new TaskCompletionSource();
        var cut = Render<ToggleSwitch>(p => p
            .Add(s => s.Checked, false)
            .Add(s => s.CheckedChanged, EventCallback.Factory.Create<bool>(this, _ => pending.Task)));

        cut.Find("input").Change(true);
        cut.Find("input").HasAttribute("disabled").ShouldBeTrue();

        pending.SetResult();
        cut.WaitForAssertion(() => cut.Find("input").HasAttribute("disabled").ShouldBeFalse());
    }

    [Fact]
    public void GoBackWhenTheParentDoesNotAcceptTheChange()
    {
        // the parent ignores the change, Checked stays true
        var cut = Render<ToggleSwitch>(p => p
            .Add(s => s.Checked, true)
            .Add(s => s.CheckedChanged, (bool _) => { }));

        var before = cut.Find("input");
        before.Change(false);

        // a new input element is rendered with the real state
        var after = cut.Find("input");
        after.ShouldNotBeSameAs(before);
        after.HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void BeDisabledWhenIsDisabledIsSet()
    {
        var cut = Render<ToggleSwitch>(p => p.Add(s => s.IsDisabled, true));

        cut.Find("input").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void PassExtraAttributesToTheInput()
    {
        var cut = Render<ToggleSwitch>(p => p.AddUnmatched("aria-describedby", "hint"));

        cut.Find("input").GetAttribute("aria-describedby").ShouldBe("hint");
    }
}
