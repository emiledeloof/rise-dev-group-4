using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Rooms;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Rooms;
using Shouldly;

namespace Rise.Services.Tests.Rooms;

[Collection(DatabaseCollection.Name)]
public class RoomClosureServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Create_ReturnsId()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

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
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 15), "Maintenance");
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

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
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10), "Block 1");
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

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
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        var result = await service.DeleteAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.RoomClosures.SingleAsync(x => x.Id == closure.Id)).IsDeleted.ShouldBeTrue();

        var indexResult = await service.GetIndexAsync();
        indexResult.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Activate_SetsIsActiveTrue()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        closure.IsActive = false;
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        var result = await service.ActivateAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.RoomClosures.SingleAsync(x => x.Id == closure.Id)).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Deactivate_SetsIsActiveFalse()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        var result = await service.DeactivateAsync(closure.Id);

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.RoomClosures.SingleAsync(x => x.Id == closure.Id)).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Create_ReturnsConflict_WhenOverlappingActiveBookingExists()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var rate = room.RoomType.AddRate("Standard", 100m);
        var guest = new Guest("John Doe", "john@example.com", "+123456789", new GuestAddress("Street 1", null, "Belgium"));
        // booking: checkIn July 5, checkOut July 10 (nights 5, 6, 7, 8, 9)
        var booking = new Booking("B001", guest, new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10), 2);
        booking.AddRoom(room, rate);

        dbContext.Rooms.Add(room);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        // closure covers July 8 to July 12 -> overlaps with active booking
        var result = await service.CreateAsync(new RoomClosureRequest.Create
        {
            RoomId = room.Id,
            From = new DateOnly(2026, 7, 8),
            To = new DateOnly(2026, 7, 12),
            Reason = "Maintenance",
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldContain(e => e.Contains("An active booking already exists for this room"));
    }

    [Fact]
    public async Task Create_Succeeds_WhenClosureStartsOnSameDayBookingChecksOut()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var rate = room.RoomType.AddRate("Standard", 100m);
        var guest = new Guest("John Doe", "john@example.com", "+123456789", new GuestAddress("Street 1", null, "Belgium"));
        // booking: checkIn July 5, checkOut July 10 (guest departs morning of July 10)
        var booking = new Booking("B001", guest, new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10), 2);
        booking.AddRoom(room, rate);

        dbContext.Rooms.Add(room);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        // closure starts July 10 -> guest has checked out, so no overlap!
        var result = await service.CreateAsync(new RoomClosureRequest.Create
        {
            RoomId = room.Id,
            From = new DateOnly(2026, 7, 10),
            To = new DateOnly(2026, 7, 12),
            Reason = "Maintenance",
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Activate_ReturnsConflict_WhenOverlappingActiveBookingExists()
    {
        await using var dbContext = database.CreateDbContext();
        var type = new RoomType("Standard");
        var room = new Room("101", type);
        var rate = room.RoomType.AddRate("Standard", 100m);
        var closure = room.AddClosure(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        closure.IsActive = false;

        var guest = new Guest("John Doe", "john@example.com", "+123456789", new GuestAddress("Street 1", null, "Belgium"));
        var booking = new Booking("B001", guest, new DateOnly(2026, 7, 7), new DateOnly(2026, 7, 12), 2);
        booking.AddRoom(room, rate);

        dbContext.Rooms.Add(room);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new RoomClosureService(dbContext);
        var result = await service.ActivateAsync(closure.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldContain(e => e.Contains("An active booking already exists for this room"));
    }
}
