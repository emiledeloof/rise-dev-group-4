using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <summary>adds the place of each photo in the gallery, the existing photos keep the order they had</summary>
    public partial class AddRoomTypePhotoPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Position",
                table: "RoomTypePhoto",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // ! the old order was the id, so the photos of each type are numbered from 0 in that order
            migrationBuilder.Sql("""
                UPDATE "RoomTypePhoto" AS p
                SET "Position" = numbered."Position"
                FROM (
                    SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "RoomTypeId" ORDER BY "Id") - 1 AS "Position"
                    FROM "RoomTypePhoto"
                ) AS numbered
                WHERE numbered."Id" = p."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Position",
                table: "RoomTypePhoto");
        }
    }
}
