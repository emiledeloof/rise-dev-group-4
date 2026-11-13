using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Rooms;

namespace Rise.Persistence.Configurations.Rooms;

/// <summary>specific configuration for <see cref="RoomTypePhoto"/></summary>
internal class RoomTypePhotoConfiguration : EntityConfiguration<RoomTypePhoto>
{
    /// <summary>column rules of the room type photo table</summary>
    public override void Configure(EntityTypeBuilder<RoomTypePhoto> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Url).IsRequired();
        builder.Property(x => x.Position).IsRequired();
    }
}
