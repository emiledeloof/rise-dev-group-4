using Rise.Client.Common;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the shared <see cref="InlineAlert"/> component
/// </summary>
public class InlineAlertShould : BunitContext
{
    public InlineAlertShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    [Fact]
    public void RenderNothingWithoutAMessage()
    {
        var cut = Render<InlineAlert>(parameters => parameters.Add(p => p.Message, null));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnErrorAsAnAlert()
    {
        var cut = Render<InlineAlert>(parameters => parameters.Add(p => p.Message, "It could not be saved."));

        var alert = cut.Find(".inline-alert.is-error");
        alert.GetAttribute("role").ShouldBe("alert");
        alert.QuerySelector(".inline-alert-message")!.TextContent.ShouldBe("It could not be saved.");
        cut.FindAll(".inline-alert-close").ShouldBeEmpty();
    }

    [Fact]
    public void ShowASuccessAsAStatus()
    {
        var cut = Render<InlineAlert>(parameters => parameters
            .Add(p => p.Message, "Saved.")
            .Add(p => p.Kind, FeedbackKind.Success));

        cut.Find(".inline-alert.is-success").GetAttribute("role").ShouldBe("status");
    }

    [Fact]
    public void CallOnCloseWithItsCloseButton()
    {
        var closed = false;
        var cut = Render<InlineAlert>(parameters => parameters
            .Add(p => p.Message, "Saved.")
            .Add(p => p.OnClose, () => closed = true));

        cut.Find(".inline-alert-close").Click();

        closed.ShouldBeTrue();
    }

    [Fact]
    public void ShowItsContentUnderTheMessage()
    {
        var cut = Render<InlineAlert>(parameters => parameters
            .Add(p => p.Message, "Please correct the fields.")
            .AddChildContent("<ul class=\"errors\"><li>The email is required.</li></ul>"));

        var body = cut.Find(".inline-alert-body");
        body.QuerySelector(".inline-alert-message")!.TextContent.ShouldBe("Please correct the fields.");
        body.QuerySelector(".errors li")!.TextContent.ShouldBe("The email is required.");
    }
}
