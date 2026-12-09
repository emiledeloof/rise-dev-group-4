using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Services.Common;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Services.Rooms;
using Rise.Shared.Rooms;
using Rise.Shared.Search;
using Shouldly;

namespace Rise.Services.Tests.Rooms;

[Collection(DatabaseCollection.Name)]
public class RoomClosureIntegrationShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task EndToEnd_CreateClosure_HidesRoom_Deactivate_RestoresRoom()
    {
        int roomId;
        await using (var seedContext = database.CreateDbContext())
        {
            seedContext.GeneralSettings.Add(new GeneralSettings(false, 0m));
            var roomType = new RoomType("Standard");
            var room = new Room("101", roomType);
            room.RoomType.AddRate("Standard", 100m);
            seedContext.Rooms.Add(room);
            await seedContext.SaveChangesAsync();
            roomId = room.Id;
        }

        var stay = new SearchRequest.StayPeriod
        {
            CheckIn = new DateOnly(2026, 11, 1),
            CheckOut = new DateOnly(2026, 11, 5),
            Adults = 2,
            Rooms = 1,
        };

        // 1. Initially room is available
        await using (var dbContext = database.CreateDbContext())
        {
            var roomService = new RoomService(dbContext, new FakeLanguageProvider());
            var available = await roomService.GetAvailableAsync(stay);
            available.IsSuccess.ShouldBeTrue();
            available.Value.Rooms.ShouldContain(r => r.RoomIds.Contains(roomId));
        }

        // 2. Create closure for that period
        int closureId;
        await using (var dbContext = database.CreateDbContext())
        {
            var closureService = new RoomClosureService(dbContext);
            var createResult = await closureService.CreateAsync(new RoomClosureRequest.Create
            {
                RoomId = roomId,
                From = new DateOnly(2026, 11, 1),
                To = new DateOnly(2026, 11, 5),
                Reason = "Painting",
            });
            createResult.IsSuccess.ShouldBeTrue();
            closureId = createResult.Value;
        }

        // 3. Room is now hidden from search
        await using (var dbContext = database.CreateDbContext())
        {
            var roomService = new RoomService(dbContext, new FakeLanguageProvider());
            var available = await roomService.GetAvailableAsync(stay);
            available.IsSuccess.ShouldBeTrue();
            available.Value.Rooms.ShouldNotContain(r => r.RoomIds.Contains(roomId));
        }

        // 4. Deactivate closure
        await using (var dbContext = database.CreateDbContext())
        {
            var closureService = new RoomClosureService(dbContext);
            var deactivateResult = await closureService.DeactivateAsync(closureId);
            deactivateResult.IsSuccess.ShouldBeTrue();
        }

        // 5. Room is available again
        await using (var dbContext = database.CreateDbContext())
        {
            var roomService = new RoomService(dbContext, new FakeLanguageProvider());
            var available = await roomService.GetAvailableAsync(stay);
            available.IsSuccess.ShouldBeTrue();
            available.Value.Rooms.ShouldContain(r => r.RoomIds.Contains(roomId));
        }
    }

    private class FakeLanguageProvider : ILanguageProvider
    {
        public string Language => "en";
    }
}
