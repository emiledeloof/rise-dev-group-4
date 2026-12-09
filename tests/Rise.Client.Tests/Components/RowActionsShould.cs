using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the shared <see cref="RowActions"/> component
/// </summary>
public class RowActionsShould : BunitContext
{
    public RowActionsShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    private static string[] ButtonTexts(IRenderedComponent<RowActions> cut)
        => cut.FindAll("button, a").Select(b => b.TextContent.Trim()).ToArray();

    [Fact]
    public void ShowEditAndDeleteFirst()
    {
        var cut = Render<RowActions>(p => p
            .Add(a => a.Name, "Standard")
            .Add(a => a.OnEdit, () => { })
            .Add(a => a.OnDelete, () => { }));

        ButtonTexts(cut).ShouldBe(["Edit", "Delete"]);
        cut.Find("button.is-danger").GetAttribute("aria-label").ShouldBe("Delete Standard");
    }

    [Fact]
    public void ShowOnlyTheButtonsThatHaveACallback()
    {
        var cut = Render<RowActions>(p => p.Add(a => a.OnEdit, () => { }));

        ButtonTexts(cut).ShouldBe(["Edit"]);
    }

    [Fact]
    public void RenderEditAsLinkWhenEditHrefIsSet()
    {
        var cut = Render<RowActions>(p => p.Add(a => a.EditHref, "/admin/email-templates/x/edit"));

        cut.Find("a").GetAttribute("href").ShouldBe("/admin/email-templates/x/edit");
    }

    [Fact]
    public void AskASecondTimeBeforeDeleting()
    {
        var deleted = false;
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnEdit, () => { })
            .Add(a => a.OnDelete, () => deleted = true));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Delete").Click();

        ButtonTexts(cut).ShouldBe(["Confirm delete", "Cancel"]);
        deleted.ShouldBeFalse();
    }

    [Fact]
    public void GoBackOnCancel()
    {
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnEdit, () => { })
            .Add(a => a.OnDelete, () => { }));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Delete").Click();
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancel").Click();

        ButtonTexts(cut).ShouldBe(["Edit", "Delete"]);
    }

    [Fact]
    public void CallOnDeleteAfterConfirmAndGoBack()
    {
        var deleted = false;
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnEdit, () => { })
            .Add(a => a.OnDelete, () => deleted = true));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Delete").Click();
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Confirm delete").Click();

        deleted.ShouldBeTrue();
        ButtonTexts(cut).ShouldBe(["Edit", "Delete"]);
    }

    [Fact]
    public async Task BlockConfirmWhileDeleting()
    {
        var deleting = new TaskCompletionSource();
        var calls = 0;
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnEdit, () => { })
            .Add(a => a.OnDelete, () => { calls++; return deleting.Task; }));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Delete").Click();
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Confirm delete").Click();

        var confirm = cut.FindAll("button").Single(b => b.TextContent.Trim() == "Confirm delete");
        confirm.HasAttribute("disabled").ShouldBeTrue();
        confirm.ClassList.ShouldContain("is-loading");
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancel").HasAttribute("disabled").ShouldBeTrue();

        deleting.SetResult();

        // async wait: the sync one blocks a thread pool thread and timed out on a busy CI runner
        await cut.WaitForAssertionAsync(() => ButtonTexts(cut).ShouldBe(["Edit", "Delete"]));
        calls.ShouldBe(1);
    }

    [Fact]
    public void StayWhenOnAskDeleteRefuses()
    {
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnDelete, () => { })
            .Add(a => a.OnAskDelete, () => Task.FromResult(false)));

        cut.Find("button").Click();

        ButtonTexts(cut).ShouldBe(["Delete"]);
    }

    [Fact]
    public void BlockTheButtonsWhileBusy()
    {
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnDelete, () => { })
            .Add(a => a.IsBusy, true));

        cut.Find("button").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void DisableDeleteWithATitle()
    {
        var cut = Render<RowActions>(p => p
            .Add(a => a.OnDelete, () => { })
            .Add(a => a.IsDeleteDisabled, true)
            .Add(a => a.DeleteDisabledTitle, "Used by a rate"));

        var delete = cut.Find("button");
        delete.HasAttribute("disabled").ShouldBeTrue();
        delete.GetAttribute("title").ShouldBe("Used by a rate");
    }
}
