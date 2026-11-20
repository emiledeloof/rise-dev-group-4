using Ardalis.Result;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Rise.Client.Email;
using Rise.Shared.Email;
using Rise.Shared.Identity;
using Shouldly;
using Xunit;
using Xunit.Abstractions;

namespace Rise.Client.Tests.Email;

public class EmailTemplateEditShould : BunitContext
{
    private readonly IEmailTemplateService _templateService = Substitute.For<IEmailTemplateService>();

    public EmailTemplateEditShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton(_templateService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void DisplayTemplateDetailsAndPlaceholders()
    {
        var template = new EmailTemplateDto
        {
            Id = 1,
            Key = "BookingConfirmation",
            Name = "Booking Confirmation",
            Description = "Confirmation email description",
            Subject = "Booking Confirmation – {BookingNumber}",
            Body = "Hello {GuestName}, booking {BookingNumber} is confirmed.",
            Placeholders =
            [
                new() { Tag = "{GuestName}", Description = "Guest full name", Example = "Jane Doe" },
                new() { Tag = "{BookingNumber}", Description = "Booking ID", Example = "BK-100" }
            ]
        };

        _templateService.GetByKeyAsync("BookingConfirmation", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        cut.Find(".title").TextContent.ShouldContain("Booking Confirmation");
        cut.Find(".edit-subtitle").TextContent.ShouldContain("Confirmation email description");
        cut.Find("#subject").GetAttribute("value").ShouldBe("Booking Confirmation – {BookingNumber}");
        cut.Find("#body").GetAttribute("value").ShouldBe("Hello {GuestName}, booking {BookingNumber} is confirmed.");

        cut.Find(".placeholders-box").ShouldNotBeNull();
        cut.Markup.ShouldContain("{GuestName}");
        cut.Markup.ShouldContain("{BookingNumber}");
    }

    [Fact]
    public void SaveTemplateSuccessfully()
    {
        var template = new EmailTemplateDto
        {
            Id = 1,
            Key = "BookingConfirmation",
            Name = "Booking Confirmation",
            Subject = "Old Subject",
            Body = "Old Body",
            Placeholders = []
        };

        _templateService.GetByKeyAsync("BookingConfirmation", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        _templateService.EditAsync(Arg.Any<EmailTemplateRequest.Edit>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        cut.Find("#subject").Change("New Subject – {BookingNumber}");
        cut.Find("#body").Change("New Body with {GuestName}");

        cut.Find("form").Submit();

        _templateService.Received(1).EditAsync(
            Arg.Is<EmailTemplateRequest.Edit>(r =>
                r.Id == 1 &&
                r.Subject == "New Subject – {BookingNumber}" &&
                r.Body == "New Body with {GuestName}"),
            Arg.Any<CancellationToken>());

        cut.Find(".notification.is-success").TextContent.ShouldContain("Email template saved successfully!");
    }

    [Fact]
    public void DisplayErrorMessageWhenLoadingFails()
    {
        _templateService.GetByKeyAsync("NonExistent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.NotFound("Email template not found.")));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "NonExistent"));

        cut.Find(".notification.is-danger").TextContent.ShouldContain("Email template not found.");
    }

    [Fact]
    public void CopyTagInvokesClipboard()
    {
        var template = new EmailTemplateDto
        {
            Id = 1,
            Key = "BookingConfirmation",
            Name = "Booking Confirmation",
            Subject = "Subject",
            Body = "Body",
            Placeholders =
            [
                new() { Tag = "{GuestName}", Description = "Guest full name" }
            ]
        };

        _templateService.GetByKeyAsync("BookingConfirmation", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        var copyBtn = cut.Find(".placeholder-tag-btn");
        copyBtn.Click();

        cut.Find(".copied-badge").TextContent.ShouldBe("Copied!");
    }
}
