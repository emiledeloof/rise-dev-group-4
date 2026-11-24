using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Rooms;

namespace Rise.Persistence.Configurations.Rooms;

/// <summary>
/// Specific configuration for <see cref="Room"/>.
/// </summary>
internal class RoomConfiguration : EntityConfiguration<Room>
{
    public override void Configure(EntityTypeBuilder<Room> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.RoomNumber).IsRequired().HasMaxLength(20);
        // ! unique only among rooms that are not deleted, a deleted room frees its number
        builder.HasIndex(x => x.RoomNumber).IsUnique().HasFilter("\"IsDeleted\" = false");

        // ! restrict, a type still used by a room must never disappear with it
        builder.HasOne(x => x.RoomType)
            .WithMany()
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
