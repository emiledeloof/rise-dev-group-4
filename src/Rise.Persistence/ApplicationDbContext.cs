using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Admins;
using Rise.Domain.Bookings;
using Rise.Domain.Contact;
using Rise.Domain.Content;
using Rise.Domain.ExtraServices;
using Rise.Domain.Guests;
using Rise.Domain.Legal;
using Rise.Domain.Media;
using Rise.Domain.Promotions;
using Rise.Domain.Reviews;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Domain.SocialLinks;

namespace Rise.Persistence;

/// <summary>
/// Entrance to the database, inherits from IdentityDbContext and is basically a Unit Of Work and Repository pattern combined.
/// A <see cref="DbSet"/> is a repository for a specific type of entity.
/// The <see cref="ApplicationDbContext"/> is the Unit Of Work pattern
/// Will look very similar when switching database providers.
/// See https://hogent-web.github.io/csharp/chapters/09/slides/index.html#1
/// See https://enterprisecraftsmanship.com/posts/should-you-abstract-database/
/// </summary>
/// <param name="opts"></param>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> opts) : IdentityDbContext<IdentityUser>(opts), IDataProtectionKeyContext
{
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<RoomTypePhoto> RoomTypePhotos => Set<RoomTypePhoto>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<Rate> Rates => Set<Rate>();
    public DbSet<RefundPolicy> RefundPolicies => Set<RefundPolicy>();
    public DbSet<RoomClosure> RoomClosures => Set<RoomClosure>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingRoom> BookingRooms => Set<BookingRoom>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<BillLine> BillLines => Set<BillLine>();
    public DbSet<GeneralSettings> GeneralSettings => Set<GeneralSettings>();
    public DbSet<VatRate> VatRates => Set<VatRate>();
    public DbSet<ExtraService> ExtraServices => Set<ExtraService>();
    public DbSet<PromotionCode> PromotionCodes => Set<PromotionCode>();
    public DbSet<ContentEntry> ContentEntries => Set<ContentEntry>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();
    public DbSet<ContactRequest> ContactRequests => Set<ContactRequest>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<PlaceRating> PlaceRatings => Set<PlaceRating>();
    public DbSet<Rise.Domain.Email.EmailTemplate> EmailTemplates => Set<Rise.Domain.Email.EmailTemplate>();

    /// <summary>
    /// keys that encrypt and sign the admin auth cookie, shared by every pod so a cookie works on all of them
    /// and survives a deploy (see docs/AUTHENTICATION.md)
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // All columns in the database have a maxlength of 4000.
        // in NVARACHAR 4000 is the maximum length that can be indexed by a database.
        // Some columns need more length, but these can be set on the configuration level for that Entity in particular.
        configurationBuilder.Properties<string>().HaveMaxLength(4_000);
        // All decimals columns should have 2 digits after the comma
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Applying all types of IEntityTypeConfiguration in the Persistence project.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
