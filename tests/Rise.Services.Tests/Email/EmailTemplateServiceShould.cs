using Microsoft.EntityFrameworkCore;
using Rise.Domain.Email;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Shared.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

public class EmailTemplateServiceShould
{
    private static async Task<ApplicationDbContext> CreateDbContextAsync(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var db = new ApplicationDbContext(options);

        var template = new EmailTemplate(
            EmailTemplateKeys.BookingConfirmation,
            "Booking Confirmation",
            "Booking Confirmation – {BookingNumber}",
            "Dear {GuestName}, your booking is confirmed.",
            "Sent after payment confirmation.");

        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync();

        return db;
    }

    [Fact]
    public async Task GetAllTemplatesAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(GetAllTemplatesAsync));
        var service = new EmailTemplateService(db);

        var result = await service.GetAllAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeEmpty();
        result.Value.First().Key.ShouldBe(EmailTemplateKeys.BookingConfirmation);
    }

    [Fact]
    public async Task GetTemplateByKeyWithPlaceholdersAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(GetTemplateByKeyWithPlaceholdersAsync));
        var service = new EmailTemplateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.BookingConfirmation);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Key.ShouldBe(EmailTemplateKeys.BookingConfirmation);
        result.Value.Placeholders.ShouldNotBeEmpty();
        result.Value.Placeholders.ShouldContain(p => p.Tag == BookingConfirmationPlaceholders.GuestName);
        result.Value.Placeholders.ShouldContain(p => p.Tag == BookingConfirmationPlaceholders.BookingNumber);
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownKeyAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnNotFoundForUnknownKeyAsync));
        var service = new EmailTemplateService(db);

        var result = await service.GetByKeyAsync("NonExistentKey");

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task EditTemplateAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(EditTemplateAsync));
        var service = new EmailTemplateService(db);
        var existing = await db.EmailTemplates.FirstAsync();

        var editRequest = new EmailTemplateRequest.Edit
        {
            Id = existing.Id,
            Subject = "Updated Subject – {BookingNumber}",
            Body = "Updated body for {GuestName}."
        };

        var result = await service.EditAsync(editRequest);

        result.IsSuccess.ShouldBeTrue();
        var updated = await db.EmailTemplates.FirstAsync(t => t.Id == existing.Id);
        updated.Subject.ShouldBe("Updated Subject – {BookingNumber}");
        updated.Body.ShouldBe("Updated body for {GuestName}.");
    }

    [Fact]
    public async Task ReturnRefundDecisionPlaceholders()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnRefundDecisionPlaceholders));
        db.EmailTemplates.Add(new EmailTemplate(
            EmailTemplateKeys.RefundDecision, "Refund Decision", "Subject", "Body", "Sent when rooms are cancelled."));
        await db.SaveChangesAsync();
        var service = new EmailTemplateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.RefundDecision);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Placeholders.Select(p => p.Tag).ShouldBe(RefundDecisionPlaceholders.All.Select(p => p.Tag));
    }
}
