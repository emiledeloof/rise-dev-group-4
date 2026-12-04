using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.SocialLinks;

namespace Rise.Persistence.Configurations.SocialLinks;

/// <summary>specific configuration for <see cref="SocialLink"/></summary>
internal class SocialLinkConfiguration : EntityConfiguration<SocialLink>
{
    /// <summary>column rules of the social link table</summary>
    public override void Configure(EntityTypeBuilder<SocialLink> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(SocialLink.NameMaxLength);
        builder.Property(x => x.Url).IsRequired().HasMaxLength(SocialLink.UrlMaxLength);
        builder.Property(x => x.LogoUrl).IsRequired().HasMaxLength(SocialLink.UrlMaxLength);

        // ! a deleted link frees its name; the service also compares without case, postgres compares with it
        builder.HasIndex(x => x.Name)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}
