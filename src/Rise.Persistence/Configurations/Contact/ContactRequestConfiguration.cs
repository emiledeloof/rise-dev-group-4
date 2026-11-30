using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Contact;

namespace Rise.Persistence.Configurations.Contact;

internal class ContactRequestConfiguration : EntityConfiguration<ContactRequest>
{
    public override void Configure(EntityTypeBuilder<ContactRequest> builder)
    {
        base.Configure(builder);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(ContactRequest.MaxNameLength);

        builder.Property(c => c.Email)
            .IsRequired()
            .HasMaxLength(ContactRequest.MaxEmailLength);

        builder.Property(c => c.PhoneNumber)
            .HasMaxLength(ContactRequest.MaxPhoneLength);

        builder.Property(c => c.Subject)
            .IsRequired()
            .HasMaxLength(ContactRequest.MaxSubjectLength);

        builder.Property(c => c.Message)
            .IsRequired()
            .HasMaxLength(ContactRequest.MaxMessageLength);

        builder.HasIndex(c => c.CreatedAt);
    }
}

