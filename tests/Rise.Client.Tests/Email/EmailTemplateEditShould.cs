using Ardalis.Result;
using Bunit;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Radzen;
using Rise.Client.Common;
using Rise.Client.Email;
using Rise.Shared.Common;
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
        Services.AddRadzenComponents();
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

        _templateService.GetByKeyAsync("BookingConfirmation", "en", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        cut.Find(".title").TextContent.ShouldContain("Booking Confirmation");
        cut.Find(".edit-subtitle").TextContent.ShouldContain("Confirmation email description");
        cut.Find("#subject").GetAttribute("value").ShouldBe("Booking Confirmation – {BookingNumber}");
        SwitchMode(cut, "HTML");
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

        _templateService.GetByKeyAsync("BookingConfirmation", "en", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        _templateService.EditAsync(Arg.Any<EmailTemplateRequest.Edit>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        cut.Find("#subject").Change("New Subject – {BookingNumber}");
        SwitchMode(cut, "HTML");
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
        _templateService.GetByKeyAsync("NonExistent", "en", Arg.Any<CancellationToken>())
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

        _templateService.GetByKeyAsync("BookingConfirmation", "en", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(template)));

        var cut = Render<EmailTemplateEdit>(parameters => parameters.Add(p => p.Key, "BookingConfirmation"));

        var copyBtn = cut.Find(".placeholder-tag-btn");
        copyBtn.Click();

        cut.Find(".copied-badge").TextContent.ShouldBe("Copied!");
    }

    private static void SwitchMode(IRenderedComponent<EmailTemplateEdit> cut, string mode)
    {
        cut.FindAll(".mode-switch .rz-button").First(b => b.TextContent.Contains(mode)).Click();
    }

    private IRenderedComponent<EmailTemplateEdit> RenderWithTemplate(string body = "Body",
        List<EmailPlaceholderDto>? placeholders = null)
    {
        var template = new EmailTemplateDto
        {
            Id = 1,
            Key = "BookingConfirmation",
            Name = "Booking Confirmation",
            Subject = "Subject",
            Body = body,
            Placeholders = placeholders ?? []
        };
        _templateService.GetByKeyAsync("BookingConfirmation", "en", Arg.Any<CancellationToken>())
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

    [Fact]
    public void StartInEditMode()
    {
        var cut = RenderWithTemplate();

        cut.FindAll(".body-editor").Count.ShouldBe(1);
        cut.FindAll("#body").ShouldBeEmpty();
        cut.FindAll(".body-preview").ShouldBeEmpty();
    }

    [Fact]
    public void ShowPlaceholderExamplesInPreview()
    {
        var cut = RenderWithTemplate("<body><p>Dear {GuestName}</p></body>",
            [new() { Tag = "{GuestName}", Description = "Guest full name", Example = "Jane Doe" }]);

        SwitchMode(cut, "Preview");

        var preview = cut.Find("iframe.body-preview");
        preview.GetAttribute("srcdoc").ShouldBe("<body><p>Dear Jane Doe</p></body>");
        preview.HasAttribute("sandbox").ShouldBeTrue();
    }

    [Fact]
    public void KeepEditsWhenSwitchingModes()
    {
        var cut = RenderWithTemplate("<body><p>Old</p></body>");

        SwitchMode(cut, "HTML");
        cut.Find("#body").Change("<body><p>New</p></body>");
        SwitchMode(cut, "Preview");

        cut.Find("iframe.body-preview").GetAttribute("srcdoc").ShouldBe("<body><p>New</p></body>");
        cut.Find(".send-test-btn").HasAttribute("disabled").ShouldBeTrue();
    }

    private void ReturnTemplateIn(string language, string subject, bool isFallback = false)
    {
        _templateService.GetByKeyAsync("BookingConfirmation", language, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EmailTemplateDto>.Success(new EmailTemplateDto
            {
                Id = 1,
                Key = "BookingConfirmation",
                Name = "Booking Confirmation",
                Language = language,
                IsFallback = isFallback,
                Subject = subject,
                Body = "Body",
                Placeholders = []
            })));
    }

    [Fact]
    public void ShowALanguageButtonPerSupportedLanguage()
    {
        var cut = RenderWithTemplate();

        cut.FindAll(".language-switcher-btn").Select(b => b.TextContent.Trim())
            .ShouldBe(Languages.Supported.Select(l => l.ToUpperInvariant()));
        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("EN");
    }

    [Fact]
    public void LoadTheVersionOfTheChosenLanguage()
    {
        var cut = RenderWithTemplate();
        ReturnTemplateIn("fr", "Sujet FR");

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "FR").Click();

        cut.Find("#subject").GetAttribute("value").ShouldBe("Sujet FR");
        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("FR");
        cut.Markup.ShouldNotContain("No French version yet");
    }

    [Fact]
    public void TellTheAdminWhenTheLanguageHasNoVersionYet()
    {
        var cut = RenderWithTemplate();
        ReturnTemplateIn("de", "Subject", isFallback: true);

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "DE").Click();

        cut.Find(".notification.is-info").TextContent.ShouldContain("No German version yet");
    }

    [Fact]
    public void SaveTheChosenLanguage()
    {
        _templateService.EditAsync(Arg.Any<EmailTemplateRequest.Edit>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));
        var cut = RenderWithTemplate();
        ReturnTemplateIn("it", "Oggetto");
        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "IT").Click();

        cut.Find("#subject").Change("Oggetto nuovo");
        cut.Find("form").Submit();

        _templateService.Received(1).EditAsync(
            Arg.Is<EmailTemplateRequest.Edit>(r => r.Language == "it" && r.Subject == "Oggetto nuovo"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void LockTheLanguageButtonsWithUnsavedChanges()
    {
        var cut = RenderWithTemplate();

        cut.Find("#subject").Change("Changed subject");

        cut.FindAll(".language-switcher-btn").ShouldAllBe(b => b.HasAttribute("disabled"));
    }

    [Fact]
    public void TranslateTheSavedVersionAfterConfirmation()
    {
        _templateService.TranslateAsync(Arg.Any<EmailTemplateRequest.Translate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IEnumerable<string>>.Success(["nl", "fr", "de", "it", "pl"])));
        var cut = RenderWithTemplate();

        cut.Find(".translate-btn").Click();
        cut.Find(".translate-dialog").TextContent.ShouldContain("Dutch, French, German, Italian, Polish");
        cut.Find(".translate-confirm-btn").Click();

        _templateService.Received(1).TranslateAsync(
            Arg.Is<EmailTemplateRequest.Translate>(r => r.Id == 1 && r.Language == "en"), Arg.Any<CancellationToken>());
        cut.FindAll(".translate-dialog").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Kind.ShouldBe(FeedbackKind.Success);
    }

    [Fact]
    public void KeepTheDialogOpenWithTheErrorWhenTranslationFails()
    {
        _templateService.TranslateAsync(Arg.Any<EmailTemplateRequest.Translate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IEnumerable<string>>.Error("The translation service is unavailable, no text was changed.")));
        var cut = RenderWithTemplate();

        cut.Find(".translate-btn").Click();
        cut.Find(".translate-confirm-btn").Click();

        cut.Find(".translate-dialog .inline-alert.is-error").TextContent.ShouldContain("no text was changed");
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void DisableTranslateButtonWithUnsavedChanges()
    {
        var cut = RenderWithTemplate();

        cut.Find("#subject").Change("Changed subject");

        cut.Find(".translate-btn").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void DisableTranslateButtonForALanguageWithoutItsOwnVersion()
    {
        var cut = RenderWithTemplate();
        ReturnTemplateIn("de", "Subject", isFallback: true);

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "DE").Click();

        cut.Find(".translate-btn").HasAttribute("disabled").ShouldBeTrue();
    }
}
