using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RefundPolicyId",
                table: "Rate",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RefundPolicy",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FullRefundDays = table.Column<int>(type: "integer", nullable: false),
                    PartialRefundDays = table.Column<int>(type: "integer", nullable: false),
                    PartialRefundPercent = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefundPolicy", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rate_RefundPolicyId",
                table: "Rate",
                column: "RefundPolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundPolicy_Name",
                table: "RefundPolicy",
                column: "Name");

            migrationBuilder.AddForeignKey(
                name: "FK_Rate_RefundPolicy_RefundPolicyId",
                table: "Rate",
                column: "RefundPolicyId",
                principalTable: "RefundPolicy",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ! existing rates keep their refund rules, one policy per distinct set of rules of the refundable rates
            // CancellationPolicy 1 = Refundable, a non refundable rate has no policy
            migrationBuilder.Sql("""
                INSERT INTO "RefundPolicy" ("Name", "FullRefundDays", "PartialRefundDays", "PartialRefundPercent")
                SELECT CASE
                           WHEN rules."FullRefundDays" = 30 AND rules."PartialRefundDays" = 7 AND rules."PartialRefundPercent" = 50 THEN 'Flexible'
                           ELSE 'Refundable (' || rules."FullRefundDays" || 'd 100% / ' || rules."PartialRefundDays" || 'd ' || rules."PartialRefundPercent" || '%)'
                       END,
                       rules."FullRefundDays", rules."PartialRefundDays", rules."PartialRefundPercent"
                FROM (SELECT DISTINCT "FullRefundDays", "PartialRefundDays", "PartialRefundPercent"
                      FROM "Rate"
                      WHERE "CancellationPolicy" = 1) AS rules;

                UPDATE "Rate" AS r
                SET "RefundPolicyId" = p."Id"
                FROM "RefundPolicy" AS p
                WHERE r."CancellationPolicy" = 1
                  AND p."FullRefundDays" = r."FullRefundDays"
                  AND p."PartialRefundDays" = r."PartialRefundDays"
                  AND p."PartialRefundPercent" = r."PartialRefundPercent";
                """);

            migrationBuilder.DropColumn(
                name: "FullRefundDays",
                table: "Rate");

            migrationBuilder.DropColumn(
                name: "PartialRefundDays",
                table: "Rate");

            migrationBuilder.DropColumn(
                name: "PartialRefundPercent",
                table: "Rate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FullRefundDays",
                table: "Rate",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PartialRefundDays",
                table: "Rate",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PartialRefundPercent",
                table: "Rate",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // the rules of the policy back on each rate, the client rules for a non refundable rate
            migrationBuilder.Sql("""
                UPDATE "Rate" SET "FullRefundDays" = 30, "PartialRefundDays" = 7, "PartialRefundPercent" = 50;

                UPDATE "Rate" AS r
                SET "FullRefundDays" = p."FullRefundDays",
                    "PartialRefundDays" = p."PartialRefundDays",
                    "PartialRefundPercent" = p."PartialRefundPercent"
                FROM "RefundPolicy" AS p
                WHERE r."RefundPolicyId" = p."Id";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Rate_RefundPolicy_RefundPolicyId",
                table: "Rate");

            migrationBuilder.DropTable(
                name: "RefundPolicy");

            migrationBuilder.DropIndex(
                name: "IX_Rate_RefundPolicyId",
                table: "Rate");

            migrationBuilder.DropColumn(
                name: "RefundPolicyId",
                table: "Rate");
        }
    }
}
