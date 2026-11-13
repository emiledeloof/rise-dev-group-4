using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <summary>links each rate to the type of its room instead of the room, and drops the room name now shown from the type</summary>
    public partial class MoveRatesToRoomType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Rate_Room_RoomId",
                table: "Rate");

            migrationBuilder.DropIndex(
                name: "IX_Room_Name",
                table: "Room");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "Room");

            migrationBuilder.RenameColumn(
                name: "RoomId",
                table: "Rate",
                newName: "RoomTypeId");

            migrationBuilder.RenameIndex(
                name: "IX_Rate_RoomId",
                table: "Rate",
                newName: "IX_Rate_RoomTypeId");

            // ! the renamed column still holds the room id, it becomes the id of the type of that room before the foreign key checks it
            migrationBuilder.Sql("""
                UPDATE "Rate" AS rate
                SET "RoomTypeId" = room."RoomTypeId"
                FROM "Room" AS room
                WHERE room."Id" = rate."RoomTypeId";
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Rate_RoomType_RoomTypeId",
                table: "Rate",
                column: "RoomTypeId",
                principalTable: "RoomType",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Rate_RoomType_RoomTypeId",
                table: "Rate");

            migrationBuilder.RenameColumn(
                name: "RoomTypeId",
                table: "Rate",
                newName: "RoomId");

            migrationBuilder.RenameIndex(
                name: "IX_Rate_RoomTypeId",
                table: "Rate",
                newName: "IX_Rate_RoomId");

            // the column holds a type id again, each rate goes back to the first room of its type
            migrationBuilder.Sql("""
                UPDATE "Rate" AS rate
                SET "RoomId" = (
                    SELECT room."Id" FROM "Room" AS room
                    WHERE room."RoomTypeId" = rate."RoomId"
                    ORDER BY room."IsDeleted", room."Id"
                    LIMIT 1)
                WHERE EXISTS (SELECT 1 FROM "Room" AS room WHERE room."RoomTypeId" = rate."RoomId");
                """);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "Room",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "");

            // the room gets the name of its type back, like the seeded rooms had
            migrationBuilder.Sql("""
                UPDATE "Room" AS room
                SET "Name" = type."Name"
                FROM "RoomType" AS type
                WHERE type."Id" = room."RoomTypeId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Room_Name",
                table: "Room",
                column: "Name");

            migrationBuilder.AddForeignKey(
                name: "FK_Rate_Room_RoomId",
                table: "Rate",
                column: "RoomId",
                principalTable: "Room",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
