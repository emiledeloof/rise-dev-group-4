using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rise.Persistence.Configurations.Identity;

/// <summary>
/// Table of the ASP.NET Core Data Protection keys, written and read by the framework only.
/// </summary>
internal class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder)
    {
        // ! the key xml has no fixed size, it must not fall under the 4000 chars convention of ApplicationDbContext
        builder.Property(x => x.Xml).HasColumnType("text").Metadata.SetMaxLength(null);
    }
}
