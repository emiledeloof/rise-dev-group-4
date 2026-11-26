using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Settings;

namespace Rise.Persistence.Configurations.Settings;

/// <summary>
/// Specific configuration for <see cref="VatRate"/>.
/// </summary>
internal class VatRateConfiguration : EntityConfiguration<VatRate>
{
    public override void Configure(EntityTypeBuilder<VatRate> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Percentage).IsRequired().HasPrecision(5, 2);
        // a deleted rate frees its pct, so the admin can add it again
        builder.HasIndex(x => x.Percentage).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
