using Ardalis.Result;
using Bunit;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Rise.Client.Common;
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
    private readonly ToastService _toasts = new();

    public EmailTemplateEditShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton(_templateService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator)
            .SetClaims(new Claim(ClaimTypes.Email, "admin@example.com"));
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

        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Email template saved successfully!");
    }

    [Fact]
    public void DisplayErrorMessageWhenLoadingFails()
    {
        _templateService.GetByKeyAsync("NonExistent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.NotFound("Email template not found.")));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "NonExistent"));

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("Email template not found.");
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

    private IRenderedComponent<EmailTemplateEdit> RenderWithTemplate()
    {
        var template = new EmailTemplateDto
        {
            Id = 1,
            Key = "BookingConfirmation",
            Name = "Booking Confirmation",
            Subject = "Subject",
            Body = "Body",
            Placeholders = []
        };
        _templateService.GetByKeyAsync("BookingConfirmation", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));
        _templateService.GetTestDefaultsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateTestDefaultsDto>.Success(new EmailTemplateTestDefaultsDto { BookingNumber = "BK-1" })));

        return Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));
    }

    [Fact]
    public void OpenTestDialogWithPrefilledValues()
    {
        var cut = RenderWithTemplate();

        cut.Find(".send-test-btn").Click();

        cut.Find("#test-booking-number").GetAttribute("value").ShouldBe("BK-1");
        cut.Find("#test-recipient").GetAttribute("value").ShouldBe("admin@example.com");
    }

    [Fact]
    public void ShowSuccessAfterTestEmail()
    {
        _templateService.SendTestAsync(Arg.Any<EmailTemplateRequest.SendTest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));
        var cut = RenderWithTemplate();
        cut.Find(".send-test-btn").Click();

        cut.Find("#test-recipient").Change("me@example.com");
        cut.Find(".test-email-dialog form").Submit();

        _templateService.Received(1).SendTestAsync(
            Arg.Is<EmailTemplateRequest.SendTest>(r =>
                r.Key == "BookingConfirmation" && r.BookingNumber == "BK-1" && r.RecipientEmail == "me@example.com"),
            Arg.Any<CancellationToken>());
        cut.FindAll(".test-email-dialog").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Test email sent to me@example.com.");
    }

    [Fact]
    public void ShowErrorInDialogOnFailure()
    {
        _templateService.SendTestAsync(Arg.Any<EmailTemplateRequest.SendTest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.NotFound("Booking 'BK-1' was not found.")));
        var cut = RenderWithTemplate();
        cut.Find(".send-test-btn").Click();

        cut.Find(".test-email-dialog form").Submit();

        cut.Find(".test-email-dialog .inline-alert.is-error").TextContent.ShouldContain("Booking 'BK-1' was not found.");
    }

    [Fact]
    public void DisableTestButtonWithUnsavedChanges()
    {
        var cut = RenderWithTemplate();

        cut.Find("#subject").Change("Changed subject");

        cut.Find(".send-test-btn").HasAttribute("disabled").ShouldBeTrue();
    }
}
