using System.Security.Claims;
using Rise.Domain.Settings;
using Rise.Shared.Identity;

namespace Rise.Services.Bookings;

/// <summary>
/// limits of the general settings for a stay booked on the website, used by the search and the booking:
/// the max nb of nights and how many months ahead the check in can be
/// ! admins skip them so a manual booking can be as long and as far ahead as needed
/// </summary>
internal static class StayLimit
{
    public static Result? Check(GeneralSettings settings, DateOnly checkIn, DateOnly checkOut, ClaimsPrincipal? user)
    {
        if (user?.IsInRole(AppRoles.Administrator) == true)
            return null;

        if (checkOut.DayNumber - checkIn.DayNumber > settings.MaxBookingNights)
        {
            return Result.Invalid(new ValidationError(
                $"Stays are limited to {settings.MaxBookingNights} nights. For a longer stay please contact us."));
        }

        // utc like the StayPeriod validator on the server
        var lastCheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(settings.BookingWindowMonths);
        if (checkIn > lastCheckIn)
        {
            return Result.Invalid(new ValidationError(
                $"Bookings can be made up to {settings.BookingWindowMonths} months in advance. For a later stay please contact us."));
        }

        return null;
    }
}
