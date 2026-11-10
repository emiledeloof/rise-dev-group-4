using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;

namespace Rise.Persistence.Configurations.Bookings;

/// <summary>
/// Specific configuration for <see cref="BillLine"/>.
/// </summary>
internal class BillLineConfiguration : EntityConfiguration<BillLine>
{
    public override void Configure(EntityTypeBuilder<BillLine> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(BillLine.DescriptionMaxLength);
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.UnitPrice).IsRequired();
        builder.Property(x => x.VatPercentage).IsRequired().HasPrecision(5, 2);
        builder.Ignore(x => x.Total);
        // no navigation, the line keeps its own copy of the name and price, a later change of the extra doesn't touch old bills
        builder.HasOne<ExtraService>().WithMany().HasForeignKey(x => x.ExtraServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
