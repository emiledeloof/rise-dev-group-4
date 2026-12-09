using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Email;
using Rise.Persistence;
using Rise.Persistence.Seeding.EmailTemplates;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Email;

/// <summary>
/// tests for the email templates of <see cref="DbSeeder"/>
/// </summary>
[Collection(DatabaseCollection.Name)]
public class EmailTemplateSeedShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AddOnlyTheMissingTemplates()
    {
        // arrange, seeded before the cancellation template existed, and edited by the admin since
        await using var dbContext = database.CreateDbContext();
        dbContext.EmailTemplates.Add(new EmailTemplate(EmailTemplateKeys.BookingConfirmation, "Booking Confirmation", "Edited", "Edited", "Edited"));
        await dbContext.SaveChangesAsync();
        var seeder = new DbSeeder(dbContext, null!, null!, null!);

        // act, twice like two deployments
        await seeder.EmailTemplatesAsync();
        await seeder.EmailTemplatesAsync();

        // assert
        var templates = await dbContext.EmailTemplates.AsNoTracking().ToListAsync();
        templates.Select(x => x.Key).ShouldBe([EmailTemplateKeys.BookingConfirmation, EmailTemplateKeys.BookingConfirmationPayOnSite, EmailTemplateKeys.RefundDecision, EmailTemplateKeys.BookingCancellation, EmailTemplateKeys.PaymentLink, EmailTemplateKeys.ReviewRequest], ignoreOrder: true);
        var confirmation = templates.Single(x => x.Key == EmailTemplateKeys.BookingConfirmation);
        confirmation.TranslationIn("en").Subject.ShouldBe("Edited");
        // the languages it didn't have yet are added
        confirmation.Translations.Select(x => x.Language).ShouldBe(Rise.Domain.Common.Language.Supported, ignoreOrder: true);
        confirmation.TranslationIn("fr").Subject.ShouldBe(DefaultEmailTemplates.BookingConfirmationSubjectFr);
    }

    [Fact]
    public void HaveEveryTemplateInEveryLanguageWithTheSamePlaceholders()
    {
        foreach (var template in DefaultEmailTemplates.All())
        {
            template.Translations.Select(x => x.Language).ShouldBe(Rise.Domain.Common.Language.Supported, ignoreOrder: true);
            var english = Tags(template.TranslationIn("en"));
            foreach (var translation in template.Translations)
                Tags(translation).ShouldBe(english, $"{template.Key} {translation.Language}");
        }

        static string[] Tags(EmailTemplateTranslation t) =>
            Regex.Matches(t.Subject + t.Body, @"\{\w+\}").Select(x => x.Value).Order().ToArray();
    }

    [Fact]
    public void UseOnlyPlaceholdersTheCancellationKnows()
    {
        var tags = Regex.Matches(DefaultEmailTemplates.BookingCancellationSubject + DefaultEmailTemplates.BookingCancellationBody, @"\{\w+\}")
            .Select(x => x.Value)
            .Distinct();

        tags.ShouldBe(BookingCancellationPlaceholders.All.Select(x => x.Tag), ignoreOrder: true);
    }

    [Fact]
    public void UseOnlyPlaceholdersThePaymentLinkKnows()
    {
        var tags = Regex.Matches(DefaultEmailTemplates.PaymentLinkSubject + DefaultEmailTemplates.PaymentLinkBody, @"\{\w+\}")
            .Select(x => x.Value)
            .Distinct();

        tags.ShouldBe(PaymentLinkPlaceholders.All.Select(x => x.Tag), ignoreOrder: true);
    }

    [Fact]
    public void UseOnlyPlaceholdersTheReviewRequestKnows()
    {
        var tags = Regex.Matches(DefaultEmailTemplates.ReviewRequestSubject + DefaultEmailTemplates.ReviewRequestBody, @"\{\w+\}")
            .Select(x => x.Value)
            .Distinct();

        tags.ShouldBe(ReviewRequestPlaceholders.All.Select(x => x.Tag), ignoreOrder: true);
    }

    [Fact]
    public void KeepTheReviewLinkInEveryLanguage()
    {
        var template = DefaultEmailTemplates.All().Single(x => x.Key == EmailTemplateKeys.ReviewRequest);

        foreach (var translation in template.Translations)
            translation.Body.ShouldContain(ReviewRequestPlaceholders.ReviewLink, Case.Sensitive, translation.Language);
    }
}
