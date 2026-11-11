using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Shouldly;

namespace Rise.Client.Components;

public class AdminDialogShould : BunitContext
{
    private int _closeCount;

    private IRenderedComponent<AdminDialog> RenderDialog()
        => Render<AdminDialog>(p => p
            .Add(x => x.OnClose, () => _closeCount++)
            .Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "form"))));

    [Fact]
    public void CloseOnEscape()
    {
        var cut = RenderDialog();

        cut.Find(".admin-dialog").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        _closeCount.ShouldBe(1);
    }

    [Fact]
    public void StayOpenOnAnOtherKey()
    {
        var cut = RenderDialog();

        cut.Find(".admin-dialog").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        _closeCount.ShouldBe(0);
    }

    [Fact]
    public void CloseOnAClickNextToTheForm()
    {
        var cut = RenderDialog();

        cut.Find(".modal-background").Click();

        _closeCount.ShouldBe(1);
    }
}
