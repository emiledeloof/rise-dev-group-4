using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Media;

namespace Rise.Persistence.Configurations.Media;

/// <summary>specific configuration for <see cref="MediaFile"/></summary>
internal class MediaFileConfiguration : EntityConfiguration<MediaFile>
{
    /// <summary>column rules of the media file table</summary>
    public override void Configure(EntityTypeBuilder<MediaFile> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.FileName).IsRequired().HasMaxLength(MediaFile.FileNameMaxLength);
        builder.Property(x => x.ContentType).IsRequired().HasMaxLength(50);
        // * bytea in postgres, the library list only reads the other columns
        builder.Property(x => x.Content).IsRequired();
        builder.Property(x => x.SizeInBytes).IsRequired();
    }
}
