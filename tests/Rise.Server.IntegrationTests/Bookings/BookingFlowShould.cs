using System.Net;
using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.Identity.Accounts;
using Rise.Shared.Rooms;

namespace Rise.Server.IntegrationTests.Bookings;

/// <summary>The core workflow over http: a guest books a room, the admin sees and cancels it, the room is free again.</summary>
public class BookingFlowShould(RiseApiFactory factory) : IClassFixture<RiseApiFactory>
{
    private static readonly DateOnly CheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
    private static readonly DateOnly CheckOut = CheckIn.AddDays(3);

    [Fact]
    public async Task BookCancelAndFreeTheRoomAgain()
    {
        var guestClient = factory.CreateApiClient();

        // guest searches and picks the first free room with its cheapest rate
        var available = await GetAvailableAsync(guestClient);
        var roomType = available.Rooms.First();
        var roomId = roomType.RoomIds[0];
        var rateId = roomType.Rates.First().Id;

        // guest books it
        var request = CreateBookingRequest(roomId, rateId);
        var createResponse = await guestClient.PostAsJsonAsync("/api/bookings", request);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = (await createResponse.Content.ReadFromJsonAsync<Result<BookingResponse.Create>>())!.Value;
        booking.BookingId.ShouldBeGreaterThan(0);
        booking.BookingNumber.ShouldNotBeNullOrWhiteSpace();
        booking.TotalAmount.ShouldBeGreaterThan(0m);

        // the room is gone from the search and can't be booked twice
        (await GetAvailableAsync(guestClient)).Rooms.SelectMany(x => x.RoomIds).ShouldNotContain(roomId);
        (await guestClient.PostAsJsonAsync("/api/bookings", request)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // the admin pages are closed to the guest (identity redirects to its login page instead of a 401)
        (await guestClient.GetAsync($"/api/bookings/{booking.BookingId}")).IsSuccessStatusCode.ShouldBeFalse();

        // admin logs in and sees the booking
        var adminClient = factory.CreateApiClient();
        var loginResponse = await adminClient.PostAsJsonAsync("/api/identity/accounts/login",
            new AccountRequest.Login { Email = RiseApiFactory.AdminEmail, Password = RiseApiFactory.AdminPassword });
        loginResponse.IsSuccessStatusCode.ShouldBeTrue();

        var detail = (await adminClient.GetFromJsonAsync<Result<BookingDto.AdminDetail>>($"/api/bookings/{booking.BookingId}"))!.Value;
        detail.BookingNumber.ShouldBe(booking.BookingNumber);
        detail.Status.ShouldBe(BookingStatus.Pending);
        detail.Guest.Email.ShouldBe(request.Guest.Email);
        detail.Rooms.ShouldHaveSingleItem().RoomId.ShouldBe(roomId);

        // admin cancels the whole booking
        var cancelResponse = await adminClient.PostAsJsonAsync($"/api/bookings/{booking.BookingId}/cancel", new BookingRequest.Cancel
        {
            BookingId = booking.BookingId,
            Reason = "Integration test",
            NotifyGuest = false,
            Rooms = [.. detail.Rooms.Select(x => new BookingRequest.Cancel.RoomSelection { BookingRoomId = x.BookingRoomId })],
        });
        cancelResponse.IsSuccessStatusCode.ShouldBeTrue();
        var cancel = (await cancelResponse.Content.ReadFromJsonAsync<Result<BookingResponse.Cancel>>())!.Value;
        cancel.RemainingRoomCount.ShouldBe(0);

        // the room can be found again
        (await GetAvailableAsync(guestClient)).Rooms.SelectMany(x => x.RoomIds).ShouldContain(roomId);
    }

    private static async Task<RoomResponse.Available> GetAvailableAsync(HttpClient client)
    {
        var url = $"/api/rooms/available?checkIn={CheckIn:yyyy-MM-dd}&checkOut={CheckOut:yyyy-MM-dd}&adults=2&rooms=1";
        var result = await client.GetFromJsonAsync<Result<RoomResponse.Available>>(url);
        return result!.Value;
    }

    private static BookingRequest.Create CreateBookingRequest(int roomId, int rateId) => new()
    {
        CheckIn = CheckIn,
        CheckOut = CheckOut,
        Adults = 2,
        PaymentOption = BookingPaymentOptions.Stripe,
        Rooms = [new BookingRequest.Create.RoomSelection { RoomId = roomId, RateId = rateId }],
        Guest = new GuestRequest.Create
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = "ada@integration.test",
            PhoneNumber = "+32 470 12 34 56",
            AddressLine1 = "Main street 1",
            Country = "Belgium",
        },
    };
}
