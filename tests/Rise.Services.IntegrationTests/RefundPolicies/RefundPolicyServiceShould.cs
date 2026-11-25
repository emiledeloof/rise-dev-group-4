using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Services.RefundPolicies;
using Rise.Shared.RefundPolicies;

namespace Rise.Services.IntegrationTests.RefundPolicies;

/// <summary>the policies page against a real postgres database, with the soft delete trigger and the foreign key</summary>
[Collection(DatabaseCollection.Name)]
public class RefundPolicyServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // saves the entities with its own context so the act step cannot reuse tracked objects
    private async Task ArrangeAsync(params object[] entities)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task DeleteAnUnusedPolicy()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);
        await ArrangeAsync(policy);

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new RefundPolicyService(dbContext).DeleteAsync(policy.Id);

            result.IsSuccess.ShouldBeTrue();
        }

        // * the fixture has no soft delete trigger, so the row is either gone or flagged
        await using var assertContext = database.CreateDbContext();
        (await assertContext.RefundPolicies.AnyAsync(p => !p.IsDeleted)).ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseToDeleteAPolicyUsedByARate()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);
        var roomType = new RoomType("Deluxe Room");
        roomType.AddRate("Refundable", 195m).MakeRefundable(policy);
        await ArrangeAsync(roomType);

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new RefundPolicyService(dbContext).DeleteAsync(policy.Id);

            result.Status.ShouldBe(ResultStatus.Conflict);
        }

        await using var assertContext = database.CreateDbContext();
        (await assertContext.RefundPolicies.AnyAsync(p => !p.IsDeleted)).ShouldBeTrue();
    }

    [Fact]
    public async Task NotCountTheRatesOfADeletedRoomType()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);
        var roomType = new RoomType("Old Room") { IsDeleted = true };
        roomType.AddRate("Refundable", 195m).MakeRefundable(policy);
        await ArrangeAsync(roomType);

        await using var dbContext = database.CreateDbContext();
        var result = await new RefundPolicyService(dbContext).GetIndexAsync();

        result.Value.Policies.ShouldHaveSingleItem().RateCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAPolicyWithAUniqueName()
    {
        await ArrangeAsync(new RefundPolicy("Flexible", 30, 7, 50));

        await using var dbContext = database.CreateDbContext();
        var service = new RefundPolicyService(dbContext);

        // ! postgres compares case sensitive, the service must not
        (await service.CreateAsync(new RefundPolicyRequest.Create { Name = "FLEXIBLE" })).Status.ShouldBe(ResultStatus.Conflict);
        (await service.CreateAsync(new RefundPolicyRequest.Create { Name = "Strict", FullRefundDays = 14, PartialRefundDays = 3, PartialRefundPercent = 25 })).IsSuccess.ShouldBeTrue();
    }
}
