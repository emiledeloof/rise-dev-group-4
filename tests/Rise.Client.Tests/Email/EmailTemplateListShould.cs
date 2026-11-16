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

public class EmailTemplateListShould : BunitContext
{
    private readonly IEmailTemplateService _templateService = Substitute.For<IEmailTemplateService>();

    public EmailTemplateListShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton(_templateService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
    }

    [Fact]
    public void DisplayTemplatesList()
    {
        var templates = new List<EmailTemplateSummaryDto>
        {
            new()
            {
                Id = 1,
                Key = "BookingConfirmation",
                Name = "Booking Confirmation",
                Description = "Sent automatically to guests",
                Subject = "Booking Confirmation – {BookingNumber}"
            }
        };

        _templateService.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IEnumerable<EmailTemplateSummaryDto>>.Success(templates)));

        var cut = Render<EmailTemplateList>();

        cut.Find(".template-table").ShouldNotBeNull();
        cut.Markup.ShouldContain("Booking Confirmation");
        cut.Markup.ShouldContain("Sent automatically to guests");
        cut.Markup.ShouldContain("Booking Confirmation – {BookingNumber}");
        cut.Find("a[href='/admin/email-templates/BookingConfirmation/edit']").ShouldNotBeNull();
    }

    [Fact]
    public void DisplayErrorMessageWhenLoadingFails()
    {
        _templateService.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IEnumerable<EmailTemplateSummaryDto>>.Error("Failed to fetch templates")));

        var cut = Render<EmailTemplateList>();

        cut.Find(".notification.is-danger").TextContent.ShouldContain("Failed to fetch templates");
    }

    [Fact]
    public void DisplayEmptyStateWhenNoTemplatesFound()
    {
        _templateService.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IEnumerable<EmailTemplateSummaryDto>>.Success(new List<EmailTemplateSummaryDto>())));

        var cut = Render<EmailTemplateList>();

        cut.Find(".template-muted").TextContent.ShouldContain("No email templates available.");
    }
}
