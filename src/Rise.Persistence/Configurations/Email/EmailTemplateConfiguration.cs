using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Email;

namespace Rise.Persistence.Configurations.Email;

internal class EmailTemplateConfiguration : EntityConfiguration<EmailTemplate>
{
    public override void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        base.Configure(builder);

        builder.Property(t => t.Key)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(t => t.Key)
            .IsUnique();

        builder.Property(t => t.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Subject)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(500);

        // HTML templates easily exceed the 4000-char convention, so store them unbounded.
        builder.Property(t => t.Body)
            .IsRequired()
            .HasColumnType("text");
    }
}
