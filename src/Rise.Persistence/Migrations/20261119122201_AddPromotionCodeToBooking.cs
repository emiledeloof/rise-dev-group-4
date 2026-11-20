using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPromotionCodeToBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppliedPromotionCode",
                table: "Booking",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PromotionCodeId",
                table: "Booking",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "BookingRoom",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_Booking_PromotionCodeId",
                table: "Booking",
                column: "PromotionCodeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Booking_PromotionCode_PromotionCodeId",
                table: "Booking",
                column: "PromotionCodeId",
                principalTable: "PromotionCode",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Booking_PromotionCode_PromotionCodeId",
                table: "Booking");

            migrationBuilder.DropIndex(
                name: "IX_Booking_PromotionCodeId",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "AppliedPromotionCode",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "PromotionCodeId",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "BookingRoom");
        }
    }
}
