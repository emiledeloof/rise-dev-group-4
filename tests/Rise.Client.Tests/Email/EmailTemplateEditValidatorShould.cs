using Rise.Shared.Email;
using Shouldly;

namespace Rise.Client.Email;

public class EmailTemplateEditValidatorShould
{
    private static EmailTemplateRequest.Edit Request(string body) => new()
    {
        Id = 1,
        Subject = "Subject",
        Body = body,
    };

    [Theory]
    [InlineData("<!DOCTYPE html><html><head><title>Mail</title></head><body style=\"color: #333;\"></body></html>")]
    [InlineData("<p><br></p>")]
    [InlineData("<body>&nbsp; </body>")]
    public void RejectABodyWithoutVisibleContent(string body)
    {
        var result = new EmailTemplateRequest.Edit.Validator().Validate(Request(body));

        result.Errors.ShouldContain(e => e.ErrorMessage == "Email content is required.");
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html><head></head><body><p>Dear {GuestName},</p></body></html>")]
    [InlineData("Hello")]
    public void AcceptABodyWithText(string body)
    {
        var result = new EmailTemplateRequest.Edit.Validator().Validate(Request(body));

        result.IsValid.ShouldBeTrue();
    }
}
