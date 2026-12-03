using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Shared.Bookings;

namespace Rise.Services.Bookings;

/// <summary>
/// ! the only way in for a guest: the token from the link AND the email of the guest,
/// every guest action starts here, the booking page and the review of the stay
/// </summary>
internal static class GuestBookingQuery
{
    /// <summary>
    /// the booking of the link when the email is the one of its guest, a wrong email and an unknown token both find nothing
    /// the domain makes lowercase hex tokens, the guest may type Marie@ or add spaces
    /// </summary>
    public static IQueryable<Booking> ForGuest(this IQueryable<Booking> bookings, BookingRequest.GuestDetail request)
    {
        var token = request.Token.Trim().ToLowerInvariant();
        // the stored email is already lower case (Guest.NormalizeEmail + a check constraint), so a plain == is enough
        // and can use the unique index, a ToLower() on the column could not
        var email = Guest.NormalizeEmail(request.Email);

        return bookings.Where(x => !x.IsDeleted && x.AccessToken == token && x.Guest.Email == email);
    }
}
