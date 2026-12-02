using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Persistence;
using Rise.Shared.Bookings;

namespace Rise.Services.Bookings;

/// <summary>
/// Shared cancellation helpers used by both guest self-service (<see cref="BookingService"/>)
/// and admin cancellations (<see cref="BookingAdminService"/>).
/// </summary>
internal static class BookingCancellationHelper
{
    public static BookingRoom? FindRoom(Booking booking, int bookingRoomId)
        => booking.Rooms.SingleOrDefault(x => x.Id == bookingRoomId && !x.IsDeleted);

    /// <summary>
    /// Checks that remaining guests fit in the uncancelled rooms, cancels the selected rooms, and saves changes.
    /// The domain enforces the same invariants again and throws as the backstop.
    /// </summary>
    public static async Task<Result> SaveCancellationAsync(
        ApplicationDbContext dbContext,
        Booking booking,
        IReadOnlyCollection<RoomCancellation> cancellations,
        DateTime cancelledAt,
        string reason,
        int? adults,
        CancellationToken ctx)
    {
        var remainingRooms = booking.ActiveRooms.Except(cancellations.Select(x => x.Room)).ToList();
        var capacity = remainingRooms.Sum(x => x.Room.RoomType.MaxGuests);

        // When every room is cancelled, no remaining guests need room capacity.
        if (remainingRooms.Count > 0 && (adults ?? booking.Adults) > capacity)
        {
            return Result.Invalid(new ValidationError(nameof(BookingRequest.Cancel.Adults),
                $"The remaining rooms fit at most {capacity} guests, please enter the new number of guests."));
        }

        booking.CancelRooms(cancellations, cancelledAt, reason, adults);

        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Somebody else cancelled one of these rooms between loading and saving.
            return Result.Conflict($"A room of booking {booking.BookingNumber} was cancelled in the meantime, please reload the booking.");
        }

        return Result.Success();
    }
}
