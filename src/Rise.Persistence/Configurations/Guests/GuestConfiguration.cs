using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Guests;

namespace Rise.Persistence.Configurations.Guests;

/// <summary>
/// Specific configuration for <see cref="Guest"/>.
/// </summary>
internal class GuestConfiguration : EntityConfiguration<Guest>
{
    public override void Configure(EntityTypeBuilder<Guest> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(250);
        // sort by guest name on the admin booking list, low gain
        builder.HasIndex(x => x.Name);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(250);
        builder.HasIndex(x => x.Email).IsUnique();
        // ! the unique index compares with case, it only means "one guest per email" because every email is stored
        // in lower case (Guest.NormalizeEmail). The check makes the database refuse anything else, even raw sql or a
        // future code path that forgets the domain, so the index can never be bypassed with capitals again
        builder.ToTable(t => t.HasCheckConstraint("CK_Guest_Email_LowerCase", "\"Email\" = lower(\"Email\")"));
        builder.Property(x => x.Phone).IsRequired().HasMaxLength(50);

        // Value Object Mapping and rename of columns
        builder.OwnsOne(x => x.Address, address =>
        {
            address.Property(x => x.AddressLine1).IsRequired().HasMaxLength(250).HasColumnName(nameof(GuestAddress.AddressLine1));
            address.Property(x => x.AddressLine2).HasMaxLength(250).HasColumnName(nameof(GuestAddress.AddressLine2));
            address.Property(x => x.Country).IsRequired().HasMaxLength(100).HasColumnName(nameof(GuestAddress.Country));
        }).Navigation(x => x.Address).IsRequired();
    }
}
