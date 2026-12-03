using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailTemplateTranslations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmailTemplateTranslation",
                columns: table => new
                {
                    Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    EmailTemplateId = table.Column<int>(type: "integer", nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "text", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailTemplateTranslation", x => new { x.EmailTemplateId, x.Language });
                    table.ForeignKey(
                        name: "FK_EmailTemplateTranslation_EmailTemplate_EmailTemplateId",
                        column: x => x.EmailTemplateId,
                        principalTable: "EmailTemplate",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // the current text, maybe edited by the admin, becomes the English version
            migrationBuilder.Sql("""
                INSERT INTO "EmailTemplateTranslation" ("EmailTemplateId", "Language", "Subject", "Body")
                SELECT "Id", 'en', "Subject", "Body" FROM "EmailTemplate";
                """);

            migrationBuilder.DropColumn(
                name: "Body",
                table: "EmailTemplate");

            migrationBuilder.DropColumn(
                name: "Subject",
                table: "EmailTemplate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Body",
                table: "EmailTemplate",
                type: "text",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Subject",
                table: "EmailTemplate",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // only the English version goes back, the other languages are lost
            migrationBuilder.Sql("""
                UPDATE "EmailTemplate" t SET "Subject" = tr."Subject", "Body" = tr."Body"
                FROM "EmailTemplateTranslation" tr
                WHERE tr."EmailTemplateId" = t."Id" AND tr."Language" = 'en';
                """);

            migrationBuilder.DropTable(
                name: "EmailTemplateTranslation");
        }
    }
}
