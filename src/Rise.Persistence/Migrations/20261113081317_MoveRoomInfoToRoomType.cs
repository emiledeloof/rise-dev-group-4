using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <summary>moves the description, capacity, size, view, policies and photos from the room to its room type</summary>
    // ! the new columns are filled before the old ones are dropped, so no data is lost
    public partial class MoveRoomInfoToRoomType : Migration
    {
        // ! one room per type gives its values, the not deleted one with the smallest id
        // two rooms of the same type would otherwise copy their photos twice
        private const string FirstRoomPerType = """
            SELECT DISTINCT ON ("RoomTypeId") *
            FROM "Room"
            ORDER BY "RoomTypeId", "IsDeleted", "Id"
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------- new columns and table on the room type ----------
            migrationBuilder.AddColumn<int>(
                name: "MaxGuests",
                table: "RoomType",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "Policies",
                table: "RoomType",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SizeInSquareMeters",
                table: "RoomType",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "View",
                table: "RoomType",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RoomTypePhoto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoomTypeId = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypePhoto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomTypePhoto_RoomType_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoomTypePhoto_RoomTypeId",
                table: "RoomTypePhoto",
                column: "RoomTypeId");

            // ---------- copy the room values to its type ----------
            // the room description is the long text the guest saw, the type one stays when the room had none
            // ! cut to 1000 characters, the size of the type description column
            migrationBuilder.Sql($"""
                UPDATE "RoomType" AS t
                SET "MaxGuests" = r."MaxGuests",
                    "SizeInSquareMeters" = r."SizeInSquareMeters",
                    "View" = r."View",
                    "Policies" = r."Policies",
                    "Description" = COALESCE(LEFT(r."Description", 1000), t."Description")
                FROM ({FirstRoomPerType}) AS r
                WHERE r."RoomTypeId" = t."Id";
                """);

            // ordered by the old id, so the photos keep their display order
            migrationBuilder.Sql($"""
                INSERT INTO "RoomTypePhoto" ("RoomTypeId", "Url", "CreatedAt", "UpdatedAt", "IsDeleted")
                SELECT r."RoomTypeId", p."Url", p."CreatedAt", p."UpdatedAt", p."IsDeleted"
                FROM "RoomPhoto" AS p
                JOIN ({FirstRoomPerType}) AS r ON r."Id" = p."RoomId"
                ORDER BY p."Id";
                """);

            // ---------- old room columns and table ----------
            migrationBuilder.DropTable(
                name: "RoomPhoto");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Room");

            migrationBuilder.DropColumn(
                name: "MaxGuests",
                table: "Room");

            migrationBuilder.DropColumn(
                name: "Policies",
                table: "Room");

            migrationBuilder.DropColumn(
                name: "SizeInSquareMeters",
                table: "Room");

            migrationBuilder.DropColumn(
                name: "View",
                table: "Room");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ---------- old room columns and table back ----------
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Room",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxGuests",
                table: "Room",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "Policies",
                table: "Room",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SizeInSquareMeters",
                table: "Room",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "View",
                table: "Room",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RoomPhoto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoomId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    Url = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomPhoto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomPhoto_Room_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoomPhoto_RoomId",
                table: "RoomPhoto",
                column: "RoomId");

            // ---------- copy the type values back to every room of the type ----------
            migrationBuilder.Sql("""
                UPDATE "Room" AS r
                SET "MaxGuests" = t."MaxGuests",
                    "SizeInSquareMeters" = t."SizeInSquareMeters",
                    "View" = t."View",
                    "Policies" = t."Policies",
                    "Description" = t."Description"
                FROM "RoomType" AS t
                WHERE r."RoomTypeId" = t."Id";
                """);

            migrationBuilder.Sql("""
                INSERT INTO "RoomPhoto" ("RoomId", "Url", "CreatedAt", "UpdatedAt", "IsDeleted")
                SELECT r."Id", p."Url", p."CreatedAt", p."UpdatedAt", p."IsDeleted"
                FROM "RoomTypePhoto" AS p
                JOIN "Room" AS r ON r."RoomTypeId" = p."RoomTypeId"
                ORDER BY r."Id", p."Id";
                """);

            // ---------- new room type columns and table ----------
            migrationBuilder.DropTable(
                name: "RoomTypePhoto");

            migrationBuilder.DropColumn(
                name: "MaxGuests",
                table: "RoomType");

            migrationBuilder.DropColumn(
                name: "Policies",
                table: "RoomType");

            migrationBuilder.DropColumn(
                name: "SizeInSquareMeters",
                table: "RoomType");

            migrationBuilder.DropColumn(
                name: "View",
                table: "RoomType");
        }
    }
}
