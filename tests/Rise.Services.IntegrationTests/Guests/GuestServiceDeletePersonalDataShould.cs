using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Services.Guests;
using Rise.Services.IntegrationTests.Infrastructure;

namespace Rise.Services.IntegrationTests.Guests;

/// <summary>
/// GDPR erasure on a real postgres, the in memory provider hid a missing include once,
/// here the bookings, rooms and payments really come from the database
/// </summary>
[Collection(DatabaseCollection.Name)]
public class GuestServiceDeletePersonalDataShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task EraseTheGuestAndKeepWhatTheBillsNeed()
    {
        int guestId, openBillId, depositId, nothingId;
        await using (var dbContext = database.CreateDbContext())
        {
            var type = new RoomType("Double Room");
            var rate = type.AddRate("Standard", 100m);
            var room = new Room("101", type);
            var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));

            // left 2 days ago, the bill is still open
            var openBill = new Booking("20261101-SVM-000001", guest, Today.AddDays(-4), Today.AddDays(-2), 2);
            openBill.AddRoom(room, rate);
            openBill.SetRemarks("Allergic to nuts");

            // cancelled after paying a deposit, it can never be settled
            var deposit = new Booking("20261101-SVM-000002", guest, Today.AddDays(20), Today.AddDays(22), 2);
            var depositRoom = deposit.AddRoom(room, rate);
            deposit.AddPayment(50m).MarkAsPaid(DateTime.UtcNow.AddDays(-3));
            deposit.CancelRooms([new RoomCancellation(depositRoom, 0m)], DateTime.UtcNow.AddDays(-1), "Changed plans");

            // cancelled without paying, no bill and no money
            var nothing = new Booking("20261101-SVM-000003", guest, Today.AddDays(40), Today.AddDays(42), 2);
            var nothingRoom = nothing.AddRoom(room, rate);
            nothing.CancelRooms([new RoomCancellation(nothingRoom, 0m)], DateTime.UtcNow.AddDays(-1), "Changed plans");

            dbContext.Rooms.Add(room);
            dbContext.Bookings.AddRange(openBill, deposit, nothing);
            // the restriction was typed with capitals, postgres compares with case
            dbContext.PromotionCodes.Add(new PromotionCode("JAN10", PromotionDiscountType.Percentage, 10m, Today, Today.AddDays(90), "JAN@example.com", PromotionAppliesTo.AllRates));
            await dbContext.SaveChangesAsync();
            (guestId, openBillId, depositId, nothingId) = (guest.Id, openBill.Id, deposit.Id, nothing.Id);
        }

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new GuestService(dbContext).DeletePersonalDataAsync(guestId);
            result.IsSuccess.ShouldBeTrue();
        }

        await using (var dbContext = database.CreateDbContext())
        {
            var guest = await dbContext.Guests.SingleAsync(x => x.Id == guestId);
            guest.Name.ShouldBe(Guest.AnonymizedName);
            guest.Email.ShouldBe(Guest.AnonymizedEmail(guestId));
            guest.AnonymizedAt.ShouldNotBeNull();

            var bookings = await dbContext.Bookings.ToDictionaryAsync(x => x.Id);
            bookings[openBillId].BilledName.ShouldBe("Jan Janssens");
            bookings[openBillId].Remarks.ShouldBeNull();
            bookings[depositId].BilledName.ShouldBe("Jan Janssens");
            bookings[nothingId].BilledName.ShouldBeNull();

            (await dbContext.PromotionCodes.SingleAsync()).EmailRestriction.ShouldBe(Guest.AnonymizedEmail(guestId));
        }
    }
}
