using Ardalis.Result;
using Rise.Client.Pages;
using Rise.Shared.Contact;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Contact;

/// <summary>
/// bUnit tests for the public <see cref="Pages.Contact"/> page.
/// </summary>
public class ContactPageShould : BunitContext
{
    private readonly FakeContactService _contactService = new();

    public ContactPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IContactService>(_contactService);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void RenderContactFormAndDirectAdminEmailLink()
    {
        var cut = Render<Pages.Contact>();

        cut.Find("#contact-name");
        cut.Find("#contact-email");
        cut.Find("#contact-phone");
        cut.Find("#contact-subject");
        cut.Find("#contact-message");
        cut.Find("a.contact-email-link").GetAttribute("href").ShouldBe("mailto:stazzulavignadimaria@gmail.com");
    }

    [Fact]
    public void SubmitValidContactFormAndShowConfirmation()
    {
        var cut = Render<Pages.Contact>();

        cut.Find("#contact-name").Change("Jan Janssens");
        cut.Find("#contact-email").Change("jan@example.com");
        cut.Find("#contact-phone").Change("+32 470 12 34 56");
        cut.Find("#contact-subject").Change("Availability in August");
        cut.Find("#contact-message").Change("Could we book two rooms for August?");
        cut.Find("form").Submit();

        var sent = _contactService.LastRequest.ShouldNotBeNull();
        sent.Name.ShouldBe("Jan Janssens");
        sent.Email.ShouldBe("jan@example.com");
        sent.PhoneNumber.ShouldBe("+32 470 12 34 56");
        sent.Subject.ShouldBe("Availability in August");
        sent.Message.ShouldBe("Could we book two rooms for August?");

        cut.Find(".contact-success").TextContent.ShouldContain("Thank you for your message");
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void AllowSendingAnotherMessageAfterSuccess()
    {
        var cut = Render<Pages.Contact>();
        cut.Find("#contact-name").Change("Jan Janssens");
        cut.Find("#contact-email").Change("jan@example.com");
        cut.Find("#contact-subject").Change("Question");
        cut.Find("#contact-message").Change("Message text");
        cut.Find("form").Submit();

        cut.Find(".contact-another").Click();

        cut.FindAll(".contact-success").ShouldBeEmpty();
        cut.Find("#contact-name").GetAttribute("value").ShouldBeNullOrEmpty();
    }

    [Fact]
    public void NotSubmitWhenRequiredFieldsAreMissingOrEmailIsInvalid()
    {
        var cut = Render<Pages.Contact>();

        cut.Find("#contact-email").Change("not-an-email");
        cut.Find("form").Submit();

        _contactService.LastRequest.ShouldBeNull();
        cut.Find(".form-error-summary").TextContent.ShouldContain("Please correct the highlighted fields");
        cut.FindAll(".help.is-danger").ShouldNotBeEmpty();
    }

    [Fact]
    public void ShowErrorAndKeepEnteredValuesWhenSubmissionFails()
    {
        _contactService.SubmitAnswer = Result.Error("Mail server down.");
        var cut = Render<Pages.Contact>();

        cut.Find("#contact-name").Change("Marie Dubois");
        cut.Find("#contact-email").Change("marie@example.com");
        cut.Find("#contact-subject").Change("Booking");
        cut.Find("#contact-message").Change("Please confirm parking.");
        cut.Find("form").Submit();

        cut.Find(".contact-api-error").TextContent.ShouldContain("Mail server down.");
        cut.Find("#contact-name").GetAttribute("value").ShouldBe("Marie Dubois");
        cut.Find("#contact-email").GetAttribute("value").ShouldBe("marie@example.com");
    }
}
