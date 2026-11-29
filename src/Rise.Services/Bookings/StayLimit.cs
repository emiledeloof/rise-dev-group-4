using System.Security.Claims;
using Rise.Domain.Settings;
using Rise.Shared.Identity;

namespace Rise.Services.Bookings;

/// <summary>
/// max nb of nights a guest can book on the website, used by the search and the booking
/// ! admins skip it so a manual booking can be as long as needed
/// </summary>
internal static class StayLimit
{
    public static Result? Check(GeneralSettings settings, int nights, ClaimsPrincipal? user)
    {
        if (nights <= settings.MaxBookingNights || user?.IsInRole(AppRoles.Administrator) == true)
            return null;

        return Result.Invalid(new ValidationError(
            $"Stays are limited to {settings.MaxBookingNights} nights. For a longer stay please contact us."));
    }
}
