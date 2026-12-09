using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegalTextEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // the legal tab manages pdfs now (LegalDocument), the placeholder texts of the legal page are read by nothing
            // ! the seeder only adds missing entries, so the rows of a database seeded before stay without this
            migrationBuilder.Sql("""DELETE FROM "ContentEntry" WHERE "PageKey" = 'legal';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // nothing to restore, the seeder adds the entries again when the catalog of an older version lists them
        }
    }
}
