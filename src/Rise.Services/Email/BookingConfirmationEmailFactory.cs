using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Builds the booking confirmation email of a booking, shared by the real email and the test email.
/// </summary>
public static class BookingConfirmationEmailFactory
{
    /// <param name="booking">booking with its guest, bill lines, rooms and room types loaded</param>
    /// <param name="bookingUrl">link to the guest booking page, null leaves it out of the email</param>
    public static BookingConfirmationEmail Create(Booking booking, string? bookingUrl) => new()
    {
        GuestName = booking.ContactName,
        GuestEmail = booking.Guest.Email,
        BookingNumber = booking.BookingNumber,
        Language = booking.Language,
        IsPayOnSite = booking.PaymentOption == BookingPaymentOption.PayOnSite,
        CheckIn = booking.CheckIn,
        CheckOut = booking.CheckOut,
        Nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber,
        Adults = booking.Adults,
        // cancelled rooms are left out, the total is what the guest pays after the discount plus the extras
        TotalAmount = booking.AmountDue,
        Discount = booking.ActivePromotionDiscount,
        Rooms = booking.ActiveRooms
            .Select(r => new BookingConfirmationRoom
            {
                RoomNumber = r.Room.RoomNumber,
                RoomName = r.Room.RoomType.NameIn(booking.Language),
                RateName = r.RateName,
                PricePerNight = r.PricePerNight,
                Total = r.TotalPrice,
            })
            .ToList(),
        Extras = booking.BillLines
            .Where(x => !x.IsDeleted)
            .Select(x => new BookingConfirmationExtra
            {
                Description = x.Description,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                Total = x.Total,
            })
            .ToList(),
        BookingUrl = bookingUrl,
    };
}
