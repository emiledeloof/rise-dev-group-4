using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Contact;
using Rise.Persistence;
using Rise.Persistence.Triggers;
using Rise.Services.Contact;

namespace Rise.Services.Tests.Contact;

/// <summary>
/// Unit tests for <see cref="ContactAdminService"/>.
/// </summary>
public class ContactAdminServiceShould
{
    private static async Task<ApplicationDbContext> SeedAsync(string databaseName)
    {
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .UseTriggers(o => o.AddTrigger<EntityBeforeSaveTrigger>())
            .Options);

        var first = new ContactRequest("Claire", "claire@example.com", "Older request", "First message", "+33 6 11 22 33 44");
        var second = new ContactRequest("Matteo", "matteo@example.com", "Newer request", "Second message");
        dbContext.ContactRequests.AddRange(first, second);
        await dbContext.SaveChangesAsync();

        // Set explicit timestamps after EntityBeforeSaveTrigger ran so ordering is deterministic.
        first.CreatedAt = new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);
        second.CreatedAt = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        await dbContext.SaveChangesAsync();

        return dbContext;
    }

    [Fact]
    public async Task ListActiveRequestsNewestFirst()
    {
        await using var dbContext = await SeedAsync(nameof(ListActiveRequestsNewestFirst));

        var result = await new ContactAdminService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactRequests.Select(x => x.Subject).ShouldBe(["Newer request", "Older request"]);
        result.Value.ContactRequests[1].PhoneNumber.ShouldBe("+33 6 11 22 33 44");
    }

    [Fact]
    public async Task ExcludeSoftDeletedRequestsFromList()
    {
        await using var dbContext = await SeedAsync(nameof(ExcludeSoftDeletedRequestsFromList));
        var first = await dbContext.ContactRequests.OrderBy(x => x.Id).FirstAsync();
        dbContext.ContactRequests.Remove(first);
        await dbContext.SaveChangesAsync();

        var result = await new ContactAdminService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactRequests.Select(x => x.Subject).ShouldBe(["Newer request"]);
    }

    [Fact]
    public async Task SoftDeleteExistingContactRequest()
    {
        await using var dbContext = await SeedAsync(nameof(SoftDeleteExistingContactRequest));
        var target = await dbContext.ContactRequests.FirstAsync(x => x.Subject == "Older request");

        var result = await new ContactAdminService(dbContext).DeleteAsync(target.Id);

        result.IsSuccess.ShouldBeTrue();
        var stored = await dbContext.ContactRequests.SingleAsync(x => x.Id == target.Id);
        stored.IsDeleted.ShouldBeTrue();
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
}
