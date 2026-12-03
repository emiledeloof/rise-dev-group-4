using Rise.Client.Common;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the <see cref="ToastHost"/> of the layout
/// </summary>
public class ToastHostShould : BunitContext
{
    private readonly ToastService _toasts = new();

    public ToastHostShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton(_toasts);
    }

    [Fact]
    public void ShowEveryToast()
    {
        _toasts.Success("Saved.");
        _toasts.Error("It could not be saved.");

        var cut = Render<ToastHost>();

        cut.Find(".inline-alert.is-success").TextContent.ShouldContain("Saved.");
        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("It could not be saved.");
    }

    [Fact]
    public void ShowAToastAddedLater()
    {
        var cut = Render<ToastHost>();

        cut.InvokeAsync(() => _toasts.Error("It could not be saved."));

        cut.WaitForElement(".inline-alert.is-error");
    }

    [Fact]
    public void RemoveAToastWithItsCloseButton()
    {
        _toasts.Success("Saved.");
        var cut = Render<ToastHost>();

        cut.Find(".inline-alert-close").Click();

        _toasts.Items.ShouldBeEmpty();
        cut.FindAll(".inline-alert").ShouldBeEmpty();
    }
}
