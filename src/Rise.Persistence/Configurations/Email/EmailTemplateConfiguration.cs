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

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(500);

        // subject and body live in their own table, one row per language, removed together with the template
        builder.OwnsMany(t => t.Translations, translation =>
        {
            translation.ToTable("EmailTemplateTranslation");
            translation.WithOwner().HasForeignKey("EmailTemplateId");
            translation.HasKey("EmailTemplateId", nameof(EmailTemplateTranslation.Language));
            translation.Property(x => x.Language).HasMaxLength(2);
            translation.Property(x => x.Subject).IsRequired().HasMaxLength(200);
            // HTML templates easily exceed the 4000-char convention, so store them unbounded.
            translation.Property(x => x.Body).IsRequired().HasColumnType("text");
        });
        builder.Navigation(t => t.Translations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
