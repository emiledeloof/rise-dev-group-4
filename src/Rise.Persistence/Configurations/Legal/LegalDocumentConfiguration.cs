using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Legal;

namespace Rise.Persistence.Configurations.Legal;

/// <summary>specific configuration for <see cref="LegalDocument"/></summary>
internal class LegalDocumentConfiguration : EntityConfiguration<LegalDocument>
{
    /// <summary>column rules of the legal document table</summary>
    public override void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Kind).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Language).HasMaxLength(2);
        builder.Property(x => x.FileName).IsRequired().HasMaxLength(LegalDocument.FileNameMaxLength);
        // * bytea in postgres, the list only reads the other columns
        builder.Property(x => x.Content).IsRequired();
        builder.Property(x => x.SizeInBytes).IsRequired();
        builder.Ignore(x => x.IsMainVersion);

        // ! one live version per text and language; null is the main version, so nulls must count as equal
        builder.HasIndex(x => new { x.Kind, x.Language })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasFilter("\"IsDeleted\" = false");
    }
}
