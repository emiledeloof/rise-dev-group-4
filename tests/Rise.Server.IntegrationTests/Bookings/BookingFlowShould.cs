using System.Net;
using System.Net.Http.Json;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.Bookings;

namespace Rise.Server.IntegrationTests.Bookings;

/// <summary>The core workflow over http: a guest books a room, the admin sees and cancels it, the room is free again.</summary>
[Collection(ApiCollection.Name)]
public class BookingFlowShould(RiseApiFactory factory)
{
    [Fact]
    public async Task BookCancelAndFreeTheRoomAgain()
    {
        var adminClient = await factory.GetAdminClientAsync();
        var room = await adminClient.CreateRoomWithRateAsync();
        var (checkIn, checkOut) = AdminApi.NextStay(3);
        var guestClient = factory.CreateApiClient(allowAutoRedirect: false);

        // guest finds the room in the search
        (await guestClient.FreeRoomIdsAsync(checkIn, checkOut)).ShouldContain(room.RoomId);

        // guest books it
        var request = AdminApi.BookingRequestFor(checkIn, checkOut, AdminApi.UniqueEmail(), room);
        var createResponse = await guestClient.PostAsJsonAsync("/api/bookings", request);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = await createResponse.ReadValueAsync<BookingResponse.Create>();
        booking.BookingId.ShouldBeGreaterThan(0);
        booking.BookingNumber.ShouldNotBeNullOrWhiteSpace();
        booking.TotalAmount.ShouldBeGreaterThan(0m);

        // the room is gone from the search and can't be booked twice
        (await guestClient.FreeRoomIdsAsync(checkIn, checkOut)).ShouldNotContain(room.RoomId);
        (await guestClient.PostAsJsonAsync("/api/bookings", request)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // the admin pages are closed to the guest
        (await guestClient.GetAsync($"/api/bookings/{booking.BookingId}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // admin sees the booking
        var detail = await (await adminClient.GetAsync($"/api/bookings/{booking.BookingId}")).ReadValueAsync<BookingDto.AdminDetail>();
        detail.BookingNumber.ShouldBe(booking.BookingNumber);
        detail.Status.ShouldBe(BookingStatus.Pending);
        detail.Guest.Email.ShouldBe(request.Guest.Email);
        detail.Rooms.ShouldHaveSingleItem().RoomId.ShouldBe(room.RoomId);

        // admin cancels the whole booking
        var cancel = await (await adminClient.PostAsJsonAsync($"/api/bookings/{booking.BookingId}/cancel", new BookingRequest.Cancel
        {
            BookingId = booking.BookingId,
            Reason = "Integration test",
            NotifyGuest = false,
            Rooms = [.. detail.Rooms.Select(x => new BookingRequest.Cancel.RoomSelection { BookingRoomId = x.BookingRoomId })],
        })).ReadValueAsync<BookingResponse.Cancel>();
        cancel.RemainingRoomCount.ShouldBe(0);

        // the room can be found again
        (await guestClient.FreeRoomIdsAsync(checkIn, checkOut)).ShouldContain(room.RoomId);
    }
}
