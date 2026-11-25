using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedVatRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "VatPercentage",
                table: "ExtraService",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 22m);

            migrationBuilder.CreateTable(
                name: "VatRate",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Percentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VatRate", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VatRate_Percentage",
                table: "VatRate",
                column: "Percentage",
                unique: true,
                filter: "\"IsDeleted\" = false");

            // the Italian VAT rates, in the migration and not the DbSeeder so production gets them too, it runs without seeding
            migrationBuilder.Sql("""
                INSERT INTO "VatRate" ("Name", "Percentage")
                VALUES ('Aliquota ordinaria', 22),
                       ('Aliquota ridotta', 10),
                       ('Aliquota ridotta', 5),
                       ('Aliquota minima', 4),
                       ('Esente', 0);
                """);

            // the global VAT must be one of the rates, an other value falls back to the standard rate
            migrationBuilder.Sql("""
                UPDATE "GeneralSettings"
                SET "VatPercentage" = 22
                WHERE "VatPercentage" NOT IN (SELECT "Percentage" FROM "VatRate");
                """);

            // the extras used the global VAT until now, they keep charging the same
            // while VAT is off they keep the 22 % column default, ready for when it is turned on
            migrationBuilder.Sql("""
                UPDATE "ExtraService"
                SET "VatPercentage" = settings."VatPercentage"
                FROM "GeneralSettings" AS settings
                WHERE settings."Id" = 1
                  AND settings."IsVatEnabled"
                  AND settings."VatPercentage" > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VatRate");

            migrationBuilder.DropColumn(
                name: "VatPercentage",
                table: "ExtraService");
        }
    }
}
