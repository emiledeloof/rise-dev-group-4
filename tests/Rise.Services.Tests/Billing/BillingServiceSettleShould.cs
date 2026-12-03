using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Services.Billing;
using Rise.Services.Bookings;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;

namespace Rise.Services.Tests.Billing;

[Collection(DatabaseCollection.Name)]
public class BillingServiceSettleShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // 2 nights at 100 with 50 already paid, so 150 is still owed, returns the booking id
    private async Task<int> SeedAsync(Action<Booking>? tweak = null)
    {
        await using var dbContext = database.CreateDbContext();
        var room = new Room("101", new RoomType("Standard Room"));
        var rate = room.RoomType.AddRate("Flexible", 100m);
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261006-SVM-000042", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        booking.AddRoom(room, rate);
        booking.AddPayment(50m).MarkAsPaid(new DateTime(2026, 10, 6, 9, 0, 0, DateTimeKind.Utc));

        // lets a test change the booking before saving, for example cancel it
        tweak?.Invoke(booking);

        dbContext.Bookings.Add(booking);
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();
        return booking.Id;
    }

    private async Task<Result<BillingDto.Bill>> SettleAsync(int bookingId)
    {
        await using var dbContext = database.CreateDbContext();
        return await new BillingService(dbContext).SettleAsync(new BillingRequest.Settle { BookingId = bookingId });
    }

    private async Task<Result<BillingDto.Bill>> UndoSettlementAsync(int bookingId)
    {
        await using var dbContext = database.CreateDbContext();
        return await new BillingService(dbContext).UndoSettlementAsync(new BillingRequest.UndoSettlement { BookingId = bookingId });
    }

    private async Task<Booking> ReadBookingAsync(int bookingId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Bookings.Include(x => x.Payments).SingleAsync(x => x.Id == bookingId);
    }

    [Fact]
    public async Task NotCloseTheBillBeforeTheRefundIsDecided()
    {
        // the guest cancelled a 2nd room and the admin didn't decide its refund yet
        var bookingId = await SeedAsync(booking =>
        {
            var room = new Room("102", new RoomType("Deluxe Room"));
            var cancelled = booking.AddRoom(room, room.RoomType.AddRate("Flexible", 80m));
            booking.CancelRooms([new RoomCancellation(cancelled, null)], new DateTime(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc), "Cancelled by the guest");
        });

        var result = await SettleAsync(bookingId);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).IsSettled.ShouldBeFalse();
    }

    // ! settling closes the bill but never adds a payment, the balance stays open
    [Fact]
    public async Task CloseTheBillWithoutAddingAPayment()
    {
        var bookingId = await SeedAsync();

        var result = await SettleAsync(bookingId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsSettled.ShouldBeTrue();
        result.Value.Status.ShouldBe(BookingStatus.Settled);
        result.Value.PaidAmount.ShouldBe(50m);
        result.Value.OutstandingBalance.ShouldBe(150m);

        var saved = await ReadBookingAsync(bookingId);
        saved.SettledAt.ShouldNotBeNull();
        saved.Payments.Count.ShouldBe(1);
    }

    // GDPR: the bill is kept 10 years, its copy of the guest must reach the database
    [Fact]
    public async Task SaveTheCopyOfTheGuestOnTheBill()
    {
        var bookingId = await SeedAsync();

        await SettleAsync(bookingId);

        var saved = await ReadBookingAsync(bookingId);
        saved.BilledName.ShouldBe("Jan Janssens");
        saved.BilledAddressLine1.ShouldBe("Koningstraat 12");
        saved.BilledCountry.ShouldBe("Belgium");
    }

    /// <summary>
    /// review: someone else booked with Jan's email (e.g. a partner sharing it), the bill must name who booked it,
    /// an invoice names the customer of that sale (VAT directive art. 226(5)), not the first booker of the email
    /// </summary>
    [Fact]
    public async Task PutWhoBookedOnTheBillNotTheFirstBookerOfTheEmail()
    {
        var bookingId = await SeedAsync(booking =>
            booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", new GuestAddress("Stationsstraat 5", "Bus 1", "Belgium")));

        var result = await SettleAsync(bookingId);

        result.Value.GuestName.ShouldBe("Marie Peeters");
        var saved = await ReadBookingAsync(bookingId);
        saved.BilledName.ShouldBe("Marie Peeters");
        saved.BilledAddressLine1.ShouldBe("Stationsstraat 5");
        saved.BilledAddressLine2.ShouldBe("Bus 1");
        saved.ContactPhone.ShouldBe("+32 499 99 99 99");
    }

    [Fact]
    public async Task RefuseASecondSettlement()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);
        var firstSettledAt = (await ReadBookingAsync(bookingId)).SettledAt;

        var result = await SettleAsync(bookingId);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).SettledAt.ShouldBe(firstSettledAt);
    }

    [Fact]
    public async Task RefuseToSettleACancelledBooking()
    {
        var bookingId = await SeedAsync(booking =>
            booking.CancelRooms([new RoomCancellation(booking.Rooms.Single(), 0m)], DateTime.UtcNow, "Guest is ill"));

        var result = await SettleAsync(bookingId);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).IsSettled.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownBooking()
    {
        var result = await SettleAsync(42);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    // ! undoing reopens the bill but keeps every payment
    [Fact]
    public async Task ReopenASettledBillAndKeepItsPayments()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);

        var result = await UndoSettlementAsync(bookingId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsSettled.ShouldBeFalse();
        result.Value.Status.ShouldNotBe(BookingStatus.Settled);
        result.Value.PaidAmount.ShouldBe(50m);

        var saved = await ReadBookingAsync(bookingId);
        saved.SettledAt.ShouldBeNull();
        saved.Payments.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SettleAgainAfterUndoingTheSettlement()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);
        await UndoSettlementAsync(bookingId);

        var result = await SettleAsync(bookingId);

        result.IsSuccess.ShouldBeTrue();
        (await ReadBookingAsync(bookingId)).IsSettled.ShouldBeTrue();
    }

    // reopening exists to correct the bill, so a new line is accepted again
    [Fact]
    public async Task AcceptNewLinesAfterUndoingTheSettlement()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);
        await UndoSettlementAsync(bookingId);

        await using var dbContext = database.CreateDbContext();
        var result = await new BillingService(dbContext).AddLineAsync(new BillingRequest.AddLine
        {
            BookingId = bookingId,
            Description = "Minibar",
            Quantity = 1,
            UnitPrice = 8m,
            VatPercentage = 22m,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.OtherServices.ShouldHaveSingleItem().Description.ShouldBe("Minibar");
    }

    [Fact]
    public async Task AcceptOnSitePaymentsAfterUndoingTheSettlement()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);
        await UndoSettlementAsync(bookingId);

        await using var dbContext = database.CreateDbContext();
        var result = await new BillingService(dbContext).RecordPaymentAsync(new BillingRequest.RecordPayment
        {
            BookingId = bookingId,
            Amount = 20m,
            Method = PaymentMethods.Cash,
        });

        result.IsSuccess.ShouldBeTrue();
        (await ReadBookingAsync(bookingId)).Payments.Count.ShouldBe(2);
    }

    [Fact]
    public async Task RefuseToUndoABillThatIsNotSettled()
    {
        var bookingId = await SeedAsync();

        var result = await UndoSettlementAsync(bookingId);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).IsSettled.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenUndoingTheSettlementOfAnUnknownBooking()
    {
        var result = await UndoSettlementAsync(42);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task RefuseNewLinesOnASettledBill()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);

        await using var dbContext = database.CreateDbContext();
        var result = await new BillingService(dbContext).AddLineAsync(new BillingRequest.AddLine
        {
            BookingId = bookingId,
            Description = "Minibar",
            Quantity = 1,
            UnitPrice = 8m,
            VatPercentage = 22m,
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task RefuseOnSitePaymentsOnASettledBill()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);

        await using var dbContext = database.CreateDbContext();
        var result = await new BillingService(dbContext).RecordPaymentAsync(new BillingRequest.RecordPayment
        {
            BookingId = bookingId,
            Amount = 20m,
            Method = PaymentMethods.Cash,
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).Payments.Count.ShouldBe(1);
    }

    [Fact]
    public async Task KeepOnSitePaymentsOfASettledBill()
    {
        var bookingId = await SeedAsync(booking => booking.RecordPayment(20m, PaymentMethod.Cash, DateTime.UtcNow));
        await SettleAsync(bookingId);
        var paymentId = (await ReadBookingAsync(bookingId)).Payments.Single(x => x.IsOnSite).Id;

        await using var dbContext = database.CreateDbContext();
        var result = await new BillingService(dbContext).DeletePaymentAsync(new BillingRequest.DeletePayment
        {
            BookingId = bookingId,
            PaymentId = paymentId,
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).Payments.ShouldAllBe(x => !x.IsDeleted);
    }

    [Fact]
    public async Task RefuseToCancelASettledBooking()
    {
        var bookingId = await SeedAsync();
        await SettleAsync(bookingId);

        await using var dbContext = database.CreateDbContext();
        var bookingRoomId = await dbContext.BookingRooms.Where(x => x.Booking.Id == bookingId).Select(x => x.Id).SingleAsync();
        // the email is not used when the cancellation is refused
        var result = await new BookingAdminService(dbContext, null!).CancelAsync(new BookingRequest.Cancel
        {
            BookingId = bookingId,
            Reason = "Guest is ill",
            Rooms = [new BookingRequest.Cancel.RoomSelection { BookingRoomId = bookingRoomId, RefundAmount = 0m }],
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await ReadBookingAsync(bookingId)).IsCancelled.ShouldBeFalse();
    }
}
