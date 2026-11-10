using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Rooms;

namespace Rise.Persistence.Configurations.Rooms;

internal class RoomClosureConfiguration : EntityConfiguration<RoomClosure>
{
    public override void Configure(EntityTypeBuilder<RoomClosure> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.From).IsRequired();
        builder.Property(x => x.To).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);

        builder.HasOne(x => x.Room)
            .WithMany(x => x.Closures)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // fast lookup in availability query
        builder.HasIndex("RoomId", nameof(RoomClosure.From), nameof(RoomClosure.To));
    }
}
