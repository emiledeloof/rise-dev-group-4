using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Bookings;

namespace Rise.Persistence.Configurations.Bookings;

/// <summary>
/// Specific configuration for <see cref="BookingRoom"/>.
/// </summary>
internal class BookingRoomConfiguration : EntityConfiguration<BookingRoom>
{
    public override void Configure(EntityTypeBuilder<BookingRoom> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.PricePerNight).IsRequired();
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(x => x.VatPercentage).IsRequired().HasPrecision(5, 2).HasDefaultValue(0m);
        builder.Property(x => x.CancellationReason).HasMaxLength(500);

        // a double submit fails instead of silently replacing the first cancellation and its refund
        builder.Property(x => x.CancelledAt).IsConcurrencyToken();

        // same for the refund decision, two admins can't decide the same refund
        builder.Property(x => x.RefundAmount).IsConcurrencyToken();

        builder.Property(x => x.RefundNote).HasMaxLength(Booking.RefundNoteMaxLength);
        // same for the refund payment, a double click doesn't record it twice
        builder.Property(x => x.RefundPaidOn).IsConcurrencyToken();

        builder.HasOne(x => x.Room)
            .WithMany()
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Rate)
            .WithMany()
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
