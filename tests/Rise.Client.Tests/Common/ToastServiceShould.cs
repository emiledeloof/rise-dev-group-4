using Ardalis.Result;
using Shouldly;

namespace Rise.Client.Common;

/// <summary>
/// tests for <see cref="ToastService"/>, plain c# so no rendering needed
/// </summary>
public class ToastServiceShould
{
    private readonly ToastService _toasts = new();

    [Fact]
    public void ShowASuccess()
    {
        _toasts.Success("Saved.");

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Message.ShouldBe("Saved.");
        toast.Kind.ShouldBe(FeedbackKind.Success);
    }

    [Fact]
    public void KeepOnlyTheThreeNewestToasts()
    {
        _toasts.Success("1");
        _toasts.Success("2");
        _toasts.Success("3");
        _toasts.Error("4");

        _toasts.Items.Select(toast => toast.Message).ShouldBe(["2", "3", "4"]);
    }

    [Fact]
    public void ShowTheSuccessTextOfASuccessfulResult()
    {
        _toasts.FromResult(Result.Success(), "Saved.", "fallback").ShouldBeTrue();

        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Saved.");
    }

    [Fact]
    public void ShowTheMessageOfTheServerForAFailedResult()
    {
        _toasts.FromResult(Result.Conflict("The name already exists."), "Saved.", "fallback").ShouldBeFalse();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Message.ShouldBe("The name already exists.");
        toast.Kind.ShouldBe(FeedbackKind.Error);
    }

    [Fact]
    public void ShowTheFallbackWhenTheServerSentNoMessage()
    {
        _toasts.FromResult(Result.NotFound(), "Saved.", "It could not be saved.");

        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("It could not be saved.");
    }

    [Fact]
    public void RemoveADismissedToast()
    {
        var changes = 0;
        _toasts.Changed += () => changes++;
        _toasts.Success("Saved.");

        _toasts.Dismiss(_toasts.Items[0].Id);

        _toasts.Items.ShouldBeEmpty();
        changes.ShouldBe(2);
    }

    [Fact]
    public async Task CloseAToastOnItsOwn()
    {
        _toasts.SuccessDuration = TimeSpan.FromMilliseconds(10);
        _toasts.Success("Saved.");
        var closed = new TaskCompletionSource();
        _toasts.Changed += () => closed.TrySetResult();

        // * waits for the change instead of a fixed delay, the test runs in parallel with many others
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        _toasts.Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IgnoreABlankMessage(string? message)
    {
        _toasts.Success("1");
        _toasts.Success("2");
        _toasts.Success("3");

        _toasts.Error(message!);

        _toasts.Items.Select(toast => toast.Message).ShouldBe(["1", "2", "3"]);
    }

    [Fact]
    public void GiveACopyOfTheToasts()
    {
        _toasts.Success("Saved.");
        var items = _toasts.Items;

        _toasts.Dismiss(items[0].Id);

        items.ShouldHaveSingleItem();
        _toasts.Items.ShouldBeEmpty();
    }
}
