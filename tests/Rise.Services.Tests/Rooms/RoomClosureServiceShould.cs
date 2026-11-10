using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Rooms;
using Rise.Shared.Rooms;
using Shouldly;

namespace Rise.Services.Tests.Rooms;

public class RoomClosureServiceShould
{
    private static ApplicationDbContext NewDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task Create_ReturnsId()
    {
        await using var dbContext = NewDbContext(nameof(Create_ReturnsId));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.CreateAsync(new RoomClosureRequest.Create
        {
            RoomId = room.Id,
            From = new DateOnly(2026, 7, 1),
            To = new DateOnly(2026, 7, 10),
            Reason = "Renovation",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeGreaterThan(0);

        var created = await dbContext.RoomClosures.FindAsync(result.Value);
        created.ShouldNotBeNull();
        created.Reason.ShouldBe("Renovation");
        created.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Create_ReturnsConflict_WhenOverlappingActiveClosureExists()
    {
        await using var dbContext = NewDbContext(nameof(Create_ReturnsConflict_WhenOverlappingActiveClosureExists));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 15), "Maintenance");
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.CreateAsync(new RoomClosureRequest.Create
        {
            RoomId = room.Id,
            From = new DateOnly(2026, 7, 1),
            To = new DateOnly(2026, 7, 6),
            Reason = "Overlap test",
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task Create_AllowsNonOverlappingDates()
    {
        await using var dbContext = NewDbContext(nameof(Create_AllowsNonOverlappingDates));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10), "Block 1");
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.CreateAsync(new RoomClosureRequest.Create
        {
            RoomId = room.Id,
            From = new DateOnly(2026, 7, 11),
            To = new DateOnly(2026, 7, 15),
            Reason = "Block 2",
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_SoftDeletes()
    {
        await using var dbContext = NewDbContext(nameof(Delete_SoftDeletes));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.DeleteAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        closure.IsDeleted.ShouldBeTrue();

        var indexResult = await service.GetIndexAsync();
        indexResult.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Activate_SetsIsActiveTrue()
    {
        await using var dbContext = NewDbContext(nameof(Activate_SetsIsActiveTrue));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        closure.IsActive = false;
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.ActivateAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        closure.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Deactivate_SetsIsActiveFalse()
    {
        await using var dbContext = NewDbContext(nameof(Deactivate_SetsIsActiveFalse));
        var type = new RoomType("Standard");
        var room = new Room("101", "Standard 101", 2, type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var service = new RoomClosureService(dbContext);
        var result = await service.DeactivateAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        closure.IsActive.ShouldBeFalse();
    }
}
