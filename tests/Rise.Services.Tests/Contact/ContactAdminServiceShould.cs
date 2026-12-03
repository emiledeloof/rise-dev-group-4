using Ardalis.Result;
using Destructurama.Attributed;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Contact;
using Rise.Persistence;
using Rise.Services.Contact;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Contact;

namespace Rise.Services.Tests.Contact;

/// <summary>
/// Unit tests for <see cref="ContactAdminService"/>.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class ContactAdminServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ApplicationDbContext> SeedAsync()
    {
        var dbContext = database.CreateDbContext();

        var olderUnread = new ContactRequest("Claire", "claire@example.com", "Older unread", "First message", "+33 6 11 22 33 44");
        var newerRead = new ContactRequest("Luc", "luc@example.com", "Newer read", "Already handled");
        newerRead.MarkAsRead(new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc));
        var newestUnread = new ContactRequest("Matteo", "matteo@example.com", "Newest unread", "Second message");

        dbContext.ContactRequests.AddRange(olderUnread, newerRead, newestUnread);
        await dbContext.SaveChangesAsync();

        // the save trigger stamps CreatedAt with now, so set the received times afterwards
        await SetCreatedAtAsync(dbContext, "Older unread", new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc));
        await SetCreatedAtAsync(dbContext, "Newer read", new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc));
        await SetCreatedAtAsync(dbContext, "Newest unread", new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc));

        dbContext.ChangeTracker.Clear();
        return dbContext;
    }

    private static Task SetCreatedAtAsync(ApplicationDbContext dbContext, string subject, DateTime createdAt)
        => dbContext.ContactRequests
            .Where(x => x.Subject == subject)
            .ExecuteUpdateAsync(x => x.SetProperty(c => c.CreatedAt, createdAt));

    [Fact]
    public async Task ListUnreadRequestsFirstThenNewestFirst()
    {
        await using var dbContext = await SeedAsync();

        var result = await new ContactAdminService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactRequests.Select(x => x.Subject).ShouldBe(["Newest unread", "Older unread", "Newer read"]);
        result.Value.ContactRequests[1].PhoneNumber.ShouldBe("+33 6 11 22 33 44");
        result.Value.ContactRequests[1].ReadAt.ShouldBeNull();
        result.Value.ContactRequests[2].ReadAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task MarkUnreadRequestAsReadAndPreserveInitialTimestamp()
    {
        await using var dbContext = await SeedAsync();
        var service = new ContactAdminService(dbContext);
        var target = await dbContext.ContactRequests.FirstAsync(x => x.Subject == "Older unread");

        var firstResult = await service.MarkAsReadAsync(target.Id);
        firstResult.IsSuccess.ShouldBeTrue();
        await using var firstContext = database.CreateDbContext();
        var initialReadAt = (await firstContext.ContactRequests.SingleAsync(x => x.Id == target.Id)).ReadAt.ShouldNotBeNull();

        var secondResult = await service.MarkAsReadAsync(target.Id);
        secondResult.IsSuccess.ShouldBeTrue();
        await using var assertContext = database.CreateDbContext();
        (await assertContext.ContactRequests.SingleAsync(x => x.Id == target.Id)).ReadAt.ShouldBe(initialReadAt);
    }

    [Fact]
    public async Task ReturnNotFoundWhenMarkingMissingRequestAsRead()
    {
        await using var dbContext = await SeedAsync();

        var result = await new ContactAdminService(dbContext).MarkAsReadAsync(9999);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task PermanentlyDeleteContactRequestAndAllPersonalData()
    {
        await using var dbContext = await SeedAsync();
        var target = await dbContext.ContactRequests.FirstAsync(x => x.Subject == "Older unread");

        var result = await new ContactAdminService(dbContext).DeleteAsync(target.Id);

        result.IsSuccess.ShouldBeTrue();
        await using var assertContext = database.CreateDbContext();
        // a hard delete, not a soft delete: the row and its personal data are gone
        (await assertContext.ContactRequests.AnyAsync(x => x.Id == target.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenDeletingMissingOrAlreadyDeletedRequest()
    {
        await using var dbContext = await SeedAsync();
        var service = new ContactAdminService(dbContext);
        var target = await dbContext.ContactRequests.FirstAsync();
        await service.DeleteAsync(target.Id);

        var missing = await service.DeleteAsync(9999);
        var alreadyDeleted = await service.DeleteAsync(target.Id);

        missing.Status.ShouldBe(ResultStatus.NotFound);
        alreadyDeleted.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Theory]
    [InlineData(nameof(ContactRequestDto.Index.Name))]
    [InlineData(nameof(ContactRequestDto.Index.Email))]
    [InlineData(nameof(ContactRequestDto.Index.PhoneNumber))]
    [InlineData(nameof(ContactRequestDto.Index.Message))]
    public void MaskPersonalFieldsInContactRequestDtoLogs(string propertyName)
    {
        var property = typeof(ContactRequestDto.Index).GetProperty(propertyName);

        property.ShouldNotBeNull();
        property.GetCustomAttributes(typeof(LogMaskedAttribute), inherit: false).ShouldNotBeEmpty();
    }
}
