using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Email;
using Rise.Persistence;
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
        templates.Select(x => x.Key).ShouldBe([EmailTemplateKeys.BookingConfirmation, EmailTemplateKeys.RefundDecision, EmailTemplateKeys.BookingCancellation], ignoreOrder: true);
        templates.Single(x => x.Key == EmailTemplateKeys.BookingConfirmation).Subject.ShouldBe("Edited");
    }

    [Fact]
    public void UseOnlyPlaceholdersTheCancellationKnows()
    {
        var tags = Regex.Matches(DefaultEmailTemplates.BookingCancellationSubject + DefaultEmailTemplates.BookingCancellationBody, @"\{\w+\}")
            .Select(x => x.Value)
            .Distinct();

        tags.ShouldBe(BookingCancellationPlaceholders.All.Select(x => x.Tag), ignoreOrder: true);
    }
}
