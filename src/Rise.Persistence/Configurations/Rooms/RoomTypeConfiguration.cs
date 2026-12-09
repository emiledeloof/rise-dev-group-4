using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Rooms;

namespace Rise.Persistence.Configurations.Rooms;

/// <summary>
/// specific configuration for <see cref="RoomType"/>
/// </summary>
internal class RoomTypeConfiguration : EntityConfiguration<RoomType>
{
    /// <summary>
    /// column rules of the room type table
    /// </summary>
    public override void Configure(EntityTypeBuilder<RoomType> builder)
    {
        base.Configure(builder);
        // same limits as the validators in the shared project
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.MaxGuests).IsRequired();
        builder.Property(x => x.View).HasMaxLength(100);
        // ! the existing types stay for sale after the migration
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // photos belong to the type, removed together with it
        builder.HasMany(x => x.Photos)
            .WithOne(x => x.RoomType)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Photos).UsePropertyAccessMode(PropertyAccessMode.Field);

        // ! restrict, the rates are referenced by bookings so they never disappear with the type
        builder.HasMany(x => x.Rates)
            .WithOne(x => x.RoomType)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // amenities are shared by the room types, the RoomTypeAmenity join table only links them
        builder.HasMany(x => x.Amenities)
            .WithMany()
            .UsingEntity("RoomTypeAmenity");
        builder.Navigation(x => x.Amenities).UsePropertyAccessMode(PropertyAccessMode.Field);

        // texts per language, one row per language, removed together with the room type
        builder.OwnsMany(x => x.Translations, translation =>
        {
            translation.ToTable("RoomTypeTranslation");
            translation.WithOwner().HasForeignKey("RoomTypeId");
            translation.HasKey("RoomTypeId", nameof(RoomTypeTranslation.Language));
            translation.Property(x => x.Language).HasMaxLength(2);
            // same limits as the english columns, every text is optional
            translation.Property(x => x.BedConfiguration).HasMaxLength(100);
            translation.Property(x => x.Name).HasMaxLength(100);
            translation.Property(x => x.Description).HasMaxLength(1000);
            translation.Property(x => x.View).HasMaxLength(100);
        });
        builder.Navigation(x => x.Translations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
