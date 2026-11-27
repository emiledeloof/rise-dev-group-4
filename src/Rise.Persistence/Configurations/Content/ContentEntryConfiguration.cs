using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Content;

namespace Rise.Persistence.Configurations.Content;

internal class ContentEntryConfiguration : EntityConfiguration<ContentEntry>
{
    public override void Configure(EntityTypeBuilder<ContentEntry> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.PageKey)
            .IsRequired()
            .HasMaxLength(ContentEntry.PageKeyMaxLength);

        builder.Property(x => x.FieldKey)
            .IsRequired()
            .HasMaxLength(ContentEntry.FieldKeyMaxLength);

        builder.Property(x => x.Language)
            .IsRequired()
            .HasMaxLength(ContentEntry.LanguageMaxLength);

        builder.Property(x => x.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        // Long texts such as privacy/terms policies can exceed the 4000-char convention.
        builder.Property(x => x.Value)
            .IsRequired()
            .HasColumnType("text");

        builder.HasIndex(x => new { x.PageKey, x.FieldKey, x.Language })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}
