using Microsoft.EntityFrameworkCore;
using Rise.Domain.Email;
using Rise.Persistence;
using Rise.Services.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

public class StoredEmailTemplateRendererShould
{
    private static ApplicationDbContext CreateDbContext(string dbName)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(dbName).Options);

    private static readonly Dictionary<string, string> Values = new()
    {
        ["{GuestName}"] = "John Doe",
        ["{BookingNumber}"] = "BK-1",
    };

    [Fact]
    public async Task ReplacePlaceholdersFromStoredTemplate()
    {
        await using var db = CreateDbContext(nameof(ReplacePlaceholdersFromStoredTemplate));
        db.EmailTemplates.Add(new EmailTemplate(
            DefaultEmailTemplates.RefundDecisionKey, "Refund Decision", "Cancelled {BookingNumber}",
            "<p>Dear {GuestName}, booking {BookingNumber}</p>", "Description"));
        await db.SaveChangesAsync();

        var rendered = await new StoredEmailTemplateRenderer(db)
            .RenderAsync(DefaultEmailTemplates.RefundDecisionKey, "en", Values, Values);

        rendered.Subject.ShouldBe("Cancelled BK-1");
        rendered.HtmlBody.ShouldBe("<p>Dear John Doe, booking BK-1</p>");
    }

    [Fact]
    public async Task UseSubjectValuesForSubjectAndBodyValuesForBody()
    {
        await using var db = CreateDbContext(nameof(UseSubjectValuesForSubjectAndBodyValuesForBody));
        db.EmailTemplates.Add(new EmailTemplate(
            DefaultEmailTemplates.RefundDecisionKey, "Refund Decision", "{GuestName}", "{GuestName}", "Description"));
        await db.SaveChangesAsync();

        var rendered = await new StoredEmailTemplateRenderer(db).RenderAsync(
            DefaultEmailTemplates.RefundDecisionKey,
            "en",
            new Dictionary<string, string> { ["{GuestName}"] = "Tom & Jerry" },
            new Dictionary<string, string> { ["{GuestName}"] = "Tom &amp; Jerry" });

        rendered.Subject.ShouldBe("Tom & Jerry");
        rendered.HtmlBody.ShouldBe("Tom &amp; Jerry");
    }

    [Fact]
    public async Task FallBackToDefaultWhenTemplateMissing()
    {
        await using var db = CreateDbContext(nameof(FallBackToDefaultWhenTemplateMissing));

        var rendered = await new StoredEmailTemplateRenderer(db)
            .RenderAsync(DefaultEmailTemplates.RefundDecisionKey, "en", Values, Values);

        rendered.Subject.ShouldBe("Your cancellation – BK-1");
        rendered.HtmlBody.ShouldContain("Dear John Doe");
    }

    [Fact]
    public async Task RenderTheLanguageOfTheBooking()
    {
        await using var db = CreateDbContext(nameof(RenderTheLanguageOfTheBooking));
        var template = new EmailTemplate(
            DefaultEmailTemplates.RefundDecisionKey, "Refund Decision", "Cancelled {BookingNumber}", "<p>Dear {GuestName}</p>", "Description");
        template.SetTranslation("fr", "Annulé {BookingNumber}", "<p>Bonjour {GuestName}</p>");
        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync();

        var rendered = await new StoredEmailTemplateRenderer(db)
            .RenderAsync(DefaultEmailTemplates.RefundDecisionKey, "fr", Values, Values);

        rendered.Subject.ShouldBe("Annulé BK-1");
        rendered.HtmlBody.ShouldBe("<p>Bonjour John Doe</p>");
    }

    [Fact]
    public async Task FallBackToEnglishWhenTheLanguageHasNoVersion()
    {
        await using var db = CreateDbContext(nameof(FallBackToEnglishWhenTheLanguageHasNoVersion));
        db.EmailTemplates.Add(new EmailTemplate(
            DefaultEmailTemplates.RefundDecisionKey, "Refund Decision", "Cancelled {BookingNumber}", "<p>Dear {GuestName}</p>", "Description"));
        await db.SaveChangesAsync();

        var rendered = await new StoredEmailTemplateRenderer(db)
            .RenderAsync(DefaultEmailTemplates.RefundDecisionKey, "pl", Values, Values);

        rendered.Subject.ShouldBe("Cancelled BK-1");
        rendered.HtmlBody.ShouldBe("<p>Dear John Doe</p>");
    }

    [Fact]
    public async Task UseTheDefaultTranslationWhenTemplateMissing()
    {
        await using var db = CreateDbContext(nameof(UseTheDefaultTranslationWhenTemplateMissing));

        var rendered = await new StoredEmailTemplateRenderer(db)
            .RenderAsync(DefaultEmailTemplates.RefundDecisionKey, "de", Values, Values);

        rendered.Subject.ShouldBe("Ihre Stornierung – BK-1");
        rendered.HtmlBody.ShouldContain("Guten Tag John Doe");
    }
}
