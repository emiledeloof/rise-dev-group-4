using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Billing;
using Rise.Services.Guests;
using Rise.Services.Invoice;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Common;
using Rise.Shared.Guests;
using Shouldly;

namespace Rise.Services.Tests.Guests;

/// <summary>
/// tests for <see cref="GuestService.DeletePersonalDataAsync"/>, the GDPR erasure of a guest, on a real postgres
/// so the bookings, rooms and payments really come from the database (in memory once hid a missing include)
/// </summary>
[Collection(DatabaseCollection.Name)]
public class GuestServiceDeletePersonalDataShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateOnly Today = EstateClock.Today();

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Guest NewGuest() => new("Jan Janssens", "jan@example.com", "+32 470 12 34 56",
        new GuestAddress("Koningstraat 12", "bus 3", "Belgium"));

    /// <summary>a guest with one booking of one room, from checkIn to checkOut</summary>
    private async Task<(ApplicationDbContext Db, Guest Guest, Booking Booking)> SeedAsync(
        DateOnly checkIn, DateOnly checkOut)
    {
        var db = database.CreateDbContext();
        var room = new Room("101", new RoomType("Standard Room"));
        var rate = room.RoomType.AddRate("Standard", 100m);
        var guest = NewGuest();
        var booking = new Booking("20261001-SVM-000001", guest, checkIn, checkOut, 2);
        booking.AddRoom(room, rate, 100m);

        db.Rooms.Add(room);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return (db, guest, booking);
    }

    [Fact]
    public async Task EraseAGuestWithOnlyPastStays()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        db.ChangeTracker.Clear();

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.IsSuccess.ShouldBeTrue();
        var saved = await db.Guests.SingleAsync(x => x.Id == guest.Id);
        saved.Name.ShouldBe(Guest.AnonymizedName);
        saved.Email.ShouldBe(Guest.AnonymizedEmail(guest.Id));
        saved.Phone.ShouldBeEmpty();
        saved.Address.AddressLine1.ShouldBeEmpty();
        saved.IsAnonymized.ShouldBeTrue();
    }

    [Fact]
    public async Task EraseAGuestWithoutAnyBooking()
    {
        var db = database.CreateDbContext();
        var guest = NewGuest();
        db.Guests.Add(guest);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task KeepTheBookingsOfTheErasedGuest()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        // the stay stays in the history and in the matrix, only who it was is gone
        var saved = await db.Bookings.Include(x => x.Guest).SingleAsync(x => x.Id == booking.Id);
        saved.IsDeleted.ShouldBeFalse();
        saved.Guest.Name.ShouldBe(Guest.AnonymizedName);
    }

    [Fact]
    public async Task EraseTheRemarksTheGuestTypedWhenBooking()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        booking.SetRemarks("Allergic to nuts, arriving with a wheelchair");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        (await db.Bookings.SingleAsync(x => x.Id == booking.Id)).Remarks.ShouldBeNull();
    }

    [Fact]
    public async Task KeepTheNameOnASettledBill()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        booking.Settle(DateTime.UtcNow.AddDays(-8));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        // a bill is kept 10 years, art. 17(3)(b) GDPR
        var bill = await new BillingService(db).GetBillAsync(booking.Id);
        bill.Value.GuestName.ShouldBe("Jan Janssens");
    }

    // review: a guest who left yesterday can be erased before the bill is settled
    [Fact]
    public async Task KeepTheNameOnABillStillOpen()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-3), Today.AddDays(-1));
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var bill = await new BillingService(db).GetBillAsync(booking.Id);
        bill.Value.GuestName.ShouldBe("Jan Janssens");
        (await db.Bookings.SingleAsync(x => x.Id == booking.Id)).BilledAddressLine1.ShouldBe("Koningstraat 12");
    }

    [Fact]
    public async Task KeepTheNameWhenTheOpenBillIsSettledAfterTheErasure()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-3), Today.AddDays(-1));
        db.ChangeTracker.Clear();
        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var settled = await new BillingService(db).SettleAsync(new Rise.Shared.Billing.BillingRequest.Settle { BookingId = booking.Id });

        settled.Value.GuestName.ShouldBe("Jan Janssens");
    }

    // review: a cancelled booking can't be settled, its deposit must still show who paid
    [Fact]
    public async Task KeepTheNameOnThePaymentOfACancelledBooking()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(30), Today.AddDays(32));
        booking.AddPayment(50m).MarkAsPaid(DateTime.UtcNow.AddDays(-5));
        booking.CancelRooms([new RoomCancellation(booking.Rooms.Single(), 0m)], DateTime.UtcNow, "Changed plans");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var invoices = await new InvoiceService(db).GetIndexAsync(new Rise.Shared.Common.QueryRequest.SkipTake { Take = 10 });
        invoices.Value.Invoices.ShouldHaveSingleItem().GuestName.ShouldBe("Jan Janssens");
    }

    [Fact]
    public async Task KeepNothingOnACancelledBookingWithoutPayment()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(30), Today.AddDays(32));
        booking.CancelRooms([new RoomCancellation(booking.Rooms.Single(), 0m)], DateTime.UtcNow, "Changed plans");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        // no bill and no money, the law asks nothing, so nothing is kept
        (await db.Bookings.SingleAsync(x => x.Id == booking.Id)).BilledName.ShouldBeNull();
    }

    /// <summary>
    /// what was typed for a booking (here by someone else with the same email) is erased too, except the name and
    /// address its bill must keep: the bill still names the person who booked it, not the first booker of the email
    /// </summary>
    [Fact]
    public async Task EraseThePhoneTypedForABookingButKeepItsBill()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", new GuestAddress("Stationsstraat 5", null, "Belgium"));
        await db.SaveChangesAsync();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var saved = await db.Bookings.SingleAsync(x => x.Id == booking.Id);
        saved.ContactPhone.ShouldBeNull();
        saved.BilledName.ShouldBe("Marie Peeters");
        saved.BilledAddressLine1.ShouldBe("Stationsstraat 5");
        // the admin screens show the erased guest, the copy is only for the bill
        saved.ContactName.ShouldBe(Guest.AnonymizedName);
    }

    [Fact]
    public async Task EraseEverythingTypedForACancelledBookingWithoutPayment()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(30), Today.AddDays(32));
        booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", new GuestAddress("Stationsstraat 5", null, "Belgium"));
        booking.CancelRooms([new RoomCancellation(booking.Rooms.Single(), 0m)], DateTime.UtcNow, "Changed plans");
        await db.SaveChangesAsync();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var saved = await db.Bookings.SingleAsync(x => x.Id == booking.Id);
        saved.ContactPhone.ShouldBeNull();
        saved.BilledName.ShouldBeNull();
        saved.BilledAddressLine1.ShouldBeNull();
        saved.BilledCountry.ShouldBeNull();
    }

    [Fact]
    public async Task RefuseAGuestWhoIsStayingNow()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(-1), Today.AddDays(2));
        db.ChangeTracker.Clear();

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await db.Guests.SingleAsync(x => x.Id == guest.Id)).Name.ShouldBe("Jan Janssens");
    }

    [Fact]
    public async Task RefuseAGuestWhoStillHasToCome()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(30), Today.AddDays(32));
        db.ChangeTracker.Clear();

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task EraseAGuestWhoseComingStayIsCancelled()
    {
        var (db, guest, booking) = await SeedAsync(Today.AddDays(30), Today.AddDays(32));
        booking.CancelRooms([new RoomCancellation(booking.Rooms.Single(), 0m)], DateTime.UtcNow, "Changed plans");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task NotFindAnUnknownGuest()
    {
        var db = database.CreateDbContext();

        var result = await new GuestService(db).DeletePersonalDataAsync(999);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task NotEraseAGuestTwice()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        db.ChangeTracker.Clear();
        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        var result = await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task CloseThePromotionCodesKeptForTheGuest()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        var forJan = new PromotionCode("JAN10", PromotionDiscountType.Percentage, 10m, Today, Today.AddDays(90), "JAN@example.com", PromotionAppliesTo.AllRates);
        var forAll = new PromotionCode("ALL10", PromotionDiscountType.Percentage, 10m, Today, Today.AddDays(90), null, PromotionAppliesTo.AllRates);
        db.PromotionCodes.AddRange(forJan, forAll);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await new GuestService(db).DeletePersonalDataAsync(guest.Id);

        // the code can't be used by anyone, it did not become a public code
        (await db.PromotionCodes.SingleAsync(x => x.Id == forJan.Id)).EmailRestriction.ShouldBe(Guest.AnonymizedEmail(guest.Id));
        (await db.PromotionCodes.SingleAsync(x => x.Id == forAll.Id)).EmailRestriction.ShouldBeNull();
    }

    [Fact]
    public async Task HideTheErasedGuestFromTheGuestList()
    {
        var (db, guest, _) = await SeedAsync(Today.AddDays(-10), Today.AddDays(-8));
        db.ChangeTracker.Clear();
        var service = new GuestService(db);

        await service.DeletePersonalDataAsync(guest.Id);
        var list = await service.GetIndexAsync(new GuestRequest.Index());

        list.Value.Guests.ShouldBeEmpty();
        list.Value.TotalCount.ShouldBe(0);
    }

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
