using Rise.Services.Email;

namespace Rise.Services.Tests.Email;

/// <summary>
/// tests for <see cref="EmailTemplateRenderer"/>
/// </summary>
public class EmailTemplateRendererShould
{
    private static readonly Dictionary<string, string> NoHtml = [];

    private static Dictionary<string, string> Guest(string name) => new() { ["{GuestName}"] = name };

    [Fact]
    public void FillAPlaceholderEverywhere()
        => EmailTemplateRenderer.Body("<p>{GuestName}, {GuestName}</p>", Guest("Marie"), NoHtml).ShouldBe("<p>Marie, Marie</p>");

    [Fact]
    public void EncodeWhatTheGuestTyped()
        => EmailTemplateRenderer.Body("<p>{GuestName}</p>", Guest("<b>Marie</b>"), NoHtml).ShouldBe("<p>&lt;b&gt;Marie&lt;/b&gt;</p>");

    [Fact]
    public void KeepTheHtmlOfAList()
        => EmailTemplateRenderer.Body("{Rooms}", Guest("Marie"), new Dictionary<string, string> { ["{Rooms}"] = EmailTemplateRenderer.List(["Suite & Spa"]) })
            .ShouldBe("<ul><li>Suite &amp; Spa</li></ul>");

    [Fact]
    public void NotFillAPlaceholderInsideAValue()
        => EmailTemplateRenderer.Body("{GuestName}", new Dictionary<string, string> { ["{GuestName}"] = "{CheckIn}", ["{CheckIn}"] = "1 May" }, NoHtml)
            .ShouldBe("{CheckIn}");

    [Fact]
    public void LeaveUnknownPlaceholdersAndCss()
        => EmailTemplateRenderer.Body("<style>p { color: red }</style>{Nope}", Guest("Marie"), NoHtml)
            .ShouldBe("<style>p { color: red }</style>{Nope}");

    [Fact]
    public void KeepTheSubjectPlainAndOnOneLine()
        => EmailTemplateRenderer.Subject("For {GuestName}", Guest("Marie & Jo\r\nBcc: x@example.com"))
            .ShouldBe("For Marie & Jo  Bcc: x@example.com");
}
