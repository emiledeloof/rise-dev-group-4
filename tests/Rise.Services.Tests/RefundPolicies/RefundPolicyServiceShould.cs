using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.RefundPolicies;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.RefundPolicies;

namespace Rise.Services.Tests.RefundPolicies;

/// <summary>the policies page against a real postgres database, with the soft delete trigger and the foreign key</summary>
[Collection(DatabaseCollection.Name)]
public class RefundPolicyServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// Flexible used by a rate, Strict unused, Old deleted
    /// </summary>
    private async Task<(ApplicationDbContext DbContext, RefundPolicy Flexible, RefundPolicy Strict)> CreateSeededContextAsync()
    {
        var dbContext = database.CreateDbContext();
        var flexible = new RefundPolicy("Flexible", 30, 7, 50);
        var strict = new RefundPolicy("Strict", 14, 3, 25);
        var old = new RefundPolicy("Old", 60, 30, 50) { IsDeleted = true };

        var roomType = new RoomType("Single Room", maxGuests: 1);
        roomType.AddRate("Refundable", 99m).MakeRefundable(flexible);
        roomType.AddRate("Archived", 89m).MakeRefundable(strict);
        roomType.Rates.Single(r => r.Name == "Archived").IsDeleted = true;

        dbContext.RefundPolicies.AddRange(flexible, strict, old);
        dbContext.RoomTypes.Add(roomType);
        await dbContext.SaveChangesAsync();
        // the service must load what it needs from the database, not reuse the tracked entities
        dbContext.ChangeTracker.Clear();
        return (dbContext, flexible, strict);
    }

    [Fact]
    public async Task ListThePoliciesByNameWithTheirRateCount()
    {
        var (dbContext, _, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        var policies = result.Value.Policies.ToList();
        policies.Select(p => p.Name).ShouldBe(["Flexible", "Strict"]);
        policies[0].RateCount.ShouldBe(1);
        policies[0].FullRefundDays.ShouldBe(30);
        policies[0].PartialRefundDays.ShouldBe(7);
        policies[0].PartialRefundPercent.ShouldBe(50);
        // * a deleted rate doesn't count, the policy can be deleted
        policies[1].RateCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAPolicy()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new RefundPolicyService(dbContext).CreateAsync(new RefundPolicyRequest.Create
        {
            Name = "  Semi-flexible  ",
            FullRefundDays = 21,
            PartialRefundDays = 5,
            PartialRefundPercent = 40,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Semi-flexible");
        var saved = await dbContext.RefundPolicies.SingleAsync();
        saved.Id.ShouldBe(result.Value.Id);
        saved.FullRefundDays.ShouldBe(21);
        saved.PartialRefundDays.ShouldBe(5);
        saved.PartialRefundPercent.ShouldBe(40);
    }

    [Theory]
    [InlineData("Flexible")]
    [InlineData(" flexible ")]
    // ! postgres compares case sensitive, the service must not
    [InlineData("FLEXIBLE")]
    public async Task NotCreateAPolicyWithANameInUse(string name)
    {
        var (dbContext, _, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).CreateAsync(new RefundPolicyRequest.Create { Name = name });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.RefundPolicies.CountAsync(p => !p.IsDeleted)).ShouldBe(2);
    }

    [Fact]
    public async Task ReuseTheNameOfADeletedPolicy()
    {
        var (dbContext, _, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).CreateAsync(new RefundPolicyRequest.Create { Name = "Old" });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task EditAPolicy()
    {
        var (dbContext, flexible, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).EditAsync(new RefundPolicyRequest.Edit
        {
            Id = flexible.Id,
            Name = "Flexible",
            FullRefundDays = 45,
            PartialRefundDays = 10,
            PartialRefundPercent = 30,
        });

        result.IsSuccess.ShouldBeTrue();
        var saved = await dbContext.RefundPolicies.SingleAsync(p => p.Id == flexible.Id);
        saved.FullRefundDays.ShouldBe(45);
        saved.PartialRefundDays.ShouldBe(10);
        saved.PartialRefundPercent.ShouldBe(30);
    }

    [Fact]
    public async Task NotEditAPolicyToTheNameOfAnother()
    {
        var (dbContext, flexible, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).EditAsync(new RefundPolicyRequest.Edit
        {
            Id = flexible.Id,
            Name = "STRICT",
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.RefundPolicies.SingleAsync(p => p.Id == flexible.Id)).Name.ShouldBe("Flexible");
    }

    [Fact]
    public async Task NotEditAnUnknownPolicy()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new RefundPolicyService(dbContext).EditAsync(new RefundPolicyRequest.Edit { Id = 42, Name = "Flexible" });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task DeleteAnUnusedPolicy()
    {
        var (dbContext, _, strict) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).DeleteAsync(strict.Id);

        result.IsSuccess.ShouldBeTrue();
        // * soft deleted by the trigger, the row stays
        (await dbContext.RefundPolicies.SingleAsync(p => p.Id == strict.Id)).IsDeleted.ShouldBeTrue();
    }

    [Fact]
    public async Task NotDeleteAPolicyInUse()
    {
        var (dbContext, flexible, _) = await CreateSeededContextAsync();
        await using var _ = dbContext;

        var result = await new RefundPolicyService(dbContext).DeleteAsync(flexible.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldHaveSingleItem().ShouldContain("1 rate");
        (await dbContext.RefundPolicies.AnyAsync(p => p.Id == flexible.Id && !p.IsDeleted)).ShouldBeTrue();
    }

    [Fact]
    public async Task NotDeleteAnUnknownPolicy()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new RefundPolicyService(dbContext).DeleteAsync(42);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task NotCountTheRatesOfADeletedRoomType()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);
        var roomType = new RoomType("Old Room") { IsDeleted = true };
        roomType.AddRate("Refundable", 195m).MakeRefundable(policy);
        await using var dbContext = database.CreateDbContext();
        dbContext.RoomTypes.Add(roomType);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RefundPolicyService(dbContext).GetIndexAsync();

        result.Value.Policies.ShouldHaveSingleItem().RateCount.ShouldBe(0);
    }
}
