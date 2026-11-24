namespace Rise.Domain.Bookings;

/// <summary>
/// Payment arrangement chosen when creating a booking.
/// Regular website bookings use <see cref="Stripe"/>; manual bookings can also choose
/// <see cref="PayOnSite"/> or <see cref="NoPaymentYet"/>.
/// </summary>
public enum BookingPaymentOption
{
    Stripe,
    PayOnSite,
    NoPaymentYet,
}
