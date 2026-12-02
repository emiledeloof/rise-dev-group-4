using Ardalis.Result;
using Destructurama.Attributed;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Contact;
using Rise.Persistence;
using Rise.Services.Contact;
using Rise.Shared.Contact;

namespace Rise.Services.Tests.Contact;

/// <summary>
/// Unit tests for <see cref="ContactAdminService"/>.
/// </summary>
public class ContactAdminServiceShould
{
    private static async Task<ApplicationDbContext> SeedAsync(string databaseName)
    {
        // Omit EntityBeforeSaveTrigger here so Remove() mirrors relational ExecuteDeleteAsync() hard-deletion in tests.
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options);

        var olderUnread = new ContactRequest("Claire", "claire@example.com", "Older unread", "First message", "+33 6 11 22 33 44")
        {
            CreatedAt = new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc),
        };
        var newerRead = new ContactRequest("Luc", "luc@example.com", "Newer read", "Already handled")
        {
            CreatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
        };
        newerRead.MarkAsRead(new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc));

        var newestUnread = new ContactRequest("Matteo", "matteo@example.com", "Newest unread", "Second message")
        {
            CreatedAt = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc),
        };

        dbContext.ContactRequests.AddRange(olderUnread, newerRead, newestUnread);
        await dbContext.SaveChangesAsync();

        return dbContext;
    }

    [Fact]
    public async Task ListUnreadRequestsFirstThenNewestFirst()
    {
        await using var dbContext = await SeedAsync(nameof(ListUnreadRequestsFirstThenNewestFirst));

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
        await using var dbContext = await SeedAsync(nameof(MarkUnreadRequestAsReadAndPreserveInitialTimestamp));
        var service = new ContactAdminService(dbContext);
        var target = await dbContext.ContactRequests.FirstAsync(x => x.Subject == "Older unread");

        var firstResult = await service.MarkAsReadAsync(target.Id);
        firstResult.IsSuccess.ShouldBeTrue();
        var initialReadAt = target.ReadAt.ShouldNotBeNull();

        var secondResult = await service.MarkAsReadAsync(target.Id);
        secondResult.IsSuccess.ShouldBeTrue();
        target.ReadAt.ShouldBe(initialReadAt);
    }

    [Fact]
    public async Task ReturnNotFoundWhenMarkingMissingRequestAsRead()
    {
        await using var dbContext = await SeedAsync(nameof(ReturnNotFoundWhenMarkingMissingRequestAsRead));

        var result = await new ContactAdminService(dbContext).MarkAsReadAsync(9999);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task PermanentlyDeleteContactRequestAndAllPersonalData()
    {
        await using var dbContext = await SeedAsync(nameof(PermanentlyDeleteContactRequestAndAllPersonalData));
        var target = await dbContext.ContactRequests.FirstAsync(x => x.Subject == "Older unread");

        var result = await new ContactAdminService(dbContext).DeleteAsync(target.Id);

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.ContactRequests.AnyAsync(x => x.Id == target.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenDeletingMissingOrAlreadyDeletedRequest()
    {
        await using var dbContext = await SeedAsync(nameof(ReturnNotFoundWhenDeletingMissingOrAlreadyDeletedRequest));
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
