using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingAccessToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccessToken",
                table: "Booking",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            // existing bookings get their own token before the unique index, md5 = 32 hex chars like the domain makes
            migrationBuilder.Sql("""UPDATE "Booking" SET "AccessToken" = md5(random()::text || "Id"::text);""");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_AccessToken",
                table: "Booking",
                column: "AccessToken",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Booking_AccessToken",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "AccessToken",
                table: "Booking");
        }
    }
}
