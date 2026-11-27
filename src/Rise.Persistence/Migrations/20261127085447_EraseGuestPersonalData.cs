using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EraseGuestPersonalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnonymizedAt",
                table: "Guest",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BilledAddressLine1",
                table: "Booking",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BilledAddressLine2",
                table: "Booking",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BilledCountry",
                table: "Booking",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BilledName",
                table: "Booking",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            // the bills settled before this version get their copy of the guest now,
            // else erasing their guest later would take the name off a bill that must be kept 10 years
            migrationBuilder.Sql("""
                UPDATE "Booking" AS b
                SET "BilledName" = g."Name",
                    "BilledAddressLine1" = g."AddressLine1",
                    "BilledAddressLine2" = g."AddressLine2",
                    "BilledCountry" = g."Country"
                FROM "Guest" AS g
                WHERE b."GuestId" = g."Id"
                  AND b."SettledAt" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnonymizedAt",
                table: "Guest");

            migrationBuilder.DropColumn(
                name: "BilledAddressLine1",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "BilledAddressLine2",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "BilledCountry",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "BilledName",
                table: "Booking");
        }
    }
}
