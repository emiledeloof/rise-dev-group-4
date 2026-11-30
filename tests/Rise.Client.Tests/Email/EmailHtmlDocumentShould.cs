using Rise.Client.Email;
using Shouldly;
using Xunit;

namespace Rise.Client.Tests.Email;

public class EmailHtmlDocumentShould
{
    private const string Document =
        "<!DOCTYPE html>\n<html><head><meta charset=\"UTF-8\"></head>\n<body style=\"color: #333;\">\n<p>Dear {GuestName},</p>\n</body>\n</html>";

    [Fact]
    public void ReturnBodyContent()
    {
        EmailHtmlDocument.GetBody(Document).ShouldBe("\n<p>Dear {GuestName},</p>\n");
    }

    [Fact]
    public void KeepHeadAndBodyAttributesWhenSettingBody()
    {
        var result = EmailHtmlDocument.SetBody(Document, "<p><strong>Hello</strong></p>");

        result.ShouldBe(
            "<!DOCTYPE html>\n<html><head><meta charset=\"UTF-8\"></head>\n<body style=\"color: #333;\"><p><strong>Hello</strong></p></body>\n</html>");
    }

    [Fact]
    public void IgnoreTagsThatOnlyStartWithBody()
    {
        EmailHtmlDocument.GetBody("<body-wrapper><p>Hi</p></body-wrapper>")
            .ShouldBe("<body-wrapper><p>Hi</p></body-wrapper>");
    }

    [Fact]
    public void TreatFragmentWithoutBodyAsBody()
    {
        EmailHtmlDocument.GetBody("<p>Hello</p>").ShouldBe("<p>Hello</p>");
        EmailHtmlDocument.SetBody("<p>Hello</p>", "<p>Bye</p>").ShouldBe("<p>Bye</p>");
    }
}
