using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Bookings;

namespace Rise.Persistence.Configurations.Bookings;

/// <summary>
/// Specific configuration for <see cref="Booking"/>.
/// </summary>
internal class BookingConfiguration : EntityConfiguration<Booking>
{
    public override void Configure(EntityTypeBuilder<Booking> builder)
    {
        base.Configure(builder);

        // ! derived from Rooms, without this EF sees a 2nd relationship to BookingRoom
        builder.Ignore(x => x.ActiveRooms);

        builder.Property(x => x.BookingNumber).IsRequired().HasMaxLength(20);
        builder.HasIndex(x => x.BookingNumber).IsUnique();
        // * unique and indexed, the guest link looks the booking up by it
        builder.Property(x => x.AccessToken).IsRequired().HasMaxLength(32);
        builder.HasIndex(x => x.AccessToken).IsUnique();
        builder.Property(x => x.CheckIn).IsRequired();
        builder.Property(x => x.CheckOut).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(Booking.RemarksMaxLength);
        // two letter code, eg nl
        builder.Property(x => x.Language).IsRequired().HasMaxLength(2);
        builder.Property(x => x.Source).HasMaxLength(Booking.SourceMaxLength);
        // ! the servers run the review e-mail job side by side, only the one that saves the sent time first sends it
        builder.Property(x => x.ReviewRequestSentAt).IsConcurrencyToken();
        // copy of the guest on a settled bill, same lengths as the guest columns
        builder.Property(x => x.BilledName).HasMaxLength(250);
        builder.Property(x => x.BilledAddressLine1).HasMaxLength(250);
        builder.Property(x => x.BilledAddressLine2).HasMaxLength(250);
        builder.Property(x => x.BilledCountry).HasMaxLength(100);
        // same length as Guest.Phone, the phone typed for this booking
        builder.Property(x => x.ContactPhone).HasMaxLength(50);
        // stored as text so the rows stay readable, existing bookings default to Stripe
        builder.Property(x => x.PaymentOption)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        // * composite index on the stay dates, used by the availability search in RoomService
        // not unique, several bookings can start or end the same day
        // ! order matters, checkin first then checkout
        builder.HasIndex(x => new { x.CheckIn, x.CheckOut });

        // sort by checkout on the admin booking list, low gain
        builder.HasIndex(x => x.CheckOut);

        builder.Property(x => x.AppliedPromotionCode).HasMaxLength(50);

        builder.HasOne(x => x.PromotionCode)
            .WithMany()
            .HasForeignKey(x => x.PromotionCodeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.Guest)
            .WithMany(x => x.Bookings)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // The booked rooms belong to the booking, so they are removed together with the booking.
        builder.HasMany(x => x.Rooms)
            .WithOne(x => x.Booking)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Payments are financial records and should never be removed implicitly.
        builder.HasMany(x => x.Payments)
            .WithOne(x => x.Booking)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Bill lines are financial records too, never removed implicitly.
        builder.HasMany(x => x.BillLines)
            .WithOne(x => x.Booking)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
