using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Services.Rooms;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Rooms;

namespace Rise.Services.Tests.Rooms;

/// <summary>
/// physical rooms on a real postgres, here the unique index on the room number really exists
/// </summary>
[Collection(DatabaseCollection.Name)]
public class RoomAdminServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListRoomsByNumberWithTheirType()
    {
        await using var dbContext = database.CreateDbContext();
        // the capacity comes from the type, shared by its rooms
        var deluxe = new RoomType("Deluxe Room", maxGuests: 3);
        dbContext.Rooms.AddRange(
            new Room("102", deluxe),
            new Room("101", deluxe));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomAdminService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Select(r => r.RoomNumber).ShouldBe(new[] { "101", "102" });
        result.Value[0].RoomTypeName.ShouldBe("Deluxe Room");
        result.Value[0].MaxGuests.ShouldBe(3);
    }

    [Fact]
    public async Task NotListDeletedRooms()
    {
        await using var dbContext = database.CreateDbContext();
        var deluxe = new RoomType("Deluxe Room");
        dbContext.Rooms.AddRange(
            new Room("101", deluxe),
            new Room("102", deluxe) { IsDeleted = true });
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomAdminService(dbContext).GetIndexAsync();

        result.Value.Select(r => r.RoomNumber).ShouldBe(new[] { "101" });
    }

    [Fact]
    public async Task CreateARoomWithItsType()
    {
        await using var dbContext = database.CreateDbContext();
        var deluxe = new RoomType("Deluxe Room");
        dbContext.RoomTypes.Add(deluxe);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomAdminService(dbContext).CreateAsync(new RoomRequest.Create
        {
            RoomNumber = " 104 ",
            RoomTypeId = deluxe.Id,
        });

        result.IsSuccess.ShouldBeTrue();
        var saved = await dbContext.Rooms.Include(r => r.RoomType).SingleAsync();
        saved.Id.ShouldBe(result.Value);
        saved.RoomNumber.ShouldBe("104");
        saved.RoomType.Name.ShouldBe("Deluxe Room");
    }

    [Fact]
    public async Task RefuseARoomNumberThatAlreadyExists()
    {
        await using var dbContext = database.CreateDbContext();
        var deluxe = new RoomType("Deluxe Room");
        dbContext.Rooms.Add(new Room("104", deluxe));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomAdminService(dbContext).CreateAsync(new RoomRequest.Create
        {
            RoomNumber = "104",
            RoomTypeId = deluxe.Id,
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.Rooms.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task AllowTheNumberOfADeletedRoom()
    {
        await using var dbContext = database.CreateDbContext();
        var deluxe = new RoomType("Deluxe Room");
        dbContext.Rooms.Add(new Room("104", deluxe) { IsDeleted = true });
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomAdminService(dbContext).CreateAsync(new RoomRequest.Create
        {
            RoomNumber = "104",
            RoomTypeId = deluxe.Id,
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownRoomType()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new RoomAdminService(dbContext).CreateAsync(new RoomRequest.Create
        {
            RoomNumber = "104",
            RoomTypeId = 42,
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.Rooms.CountAsync()).ShouldBe(0);
    }
}
