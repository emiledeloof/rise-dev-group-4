using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rise.Domain.Rooms;

namespace Rise.Persistence.Configurations.Rooms;

/// <summary>
/// Specific configuration for <see cref="RefundPolicy"/>.
/// </summary>
internal class RefundPolicyConfiguration : EntityConfiguration<RefundPolicy>
{
    public override void Configure(EntityTypeBuilder<RefundPolicy> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(RefundPolicy.NameMaxLength);
        // * the policies page sorts and checks duplicates by name
        builder.HasIndex(x => x.Name);
        builder.Property(x => x.FullRefundDays).IsRequired();
        builder.Property(x => x.PartialRefundDays).IsRequired();
        builder.Property(x => x.PartialRefundPercent).IsRequired();
    }
}
