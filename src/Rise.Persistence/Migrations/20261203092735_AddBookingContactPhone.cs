using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <summary>
    /// the phone typed for a booking, kept on the booking like the name and address (Booking.RecordBooker).
    /// No backfill on purpose: what was typed for an older booking is lost (the guest was overwritten by every booking),
    /// so an older booking keeps null and falls back to the guest (Booking.ContactPhoneOrGuest).
    /// </summary>
    public partial class AddBookingContactPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "Booking",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "Booking");
        }
    }
}
