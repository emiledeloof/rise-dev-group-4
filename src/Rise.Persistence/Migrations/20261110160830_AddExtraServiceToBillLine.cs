using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExtraServiceToBillLine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExtraServiceId",
                table: "BillLine",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillLine_ExtraServiceId",
                table: "BillLine",
                column: "ExtraServiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillLine_ExtraService_ExtraServiceId",
                table: "BillLine",
                column: "ExtraServiceId",
                principalTable: "ExtraService",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillLine_ExtraService_ExtraServiceId",
                table: "BillLine");

            migrationBuilder.DropIndex(
                name: "IX_BillLine_ExtraServiceId",
                table: "BillLine");

            migrationBuilder.DropColumn(
                name: "ExtraServiceId",
                table: "BillLine");
        }
    }
}
