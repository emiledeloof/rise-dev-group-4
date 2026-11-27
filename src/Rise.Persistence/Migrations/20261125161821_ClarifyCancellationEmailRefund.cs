using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClarifyCancellationEmailRefund : Migration
    {
        // ! literal texts, a migration must not change when the default template changes later
        private const string OldText = "Refunds follow the conditions of your rate. The estate will contact you about it.";
        private const string NewText = "If you already paid, the estate will review your refund and contact you about it.";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => ReplaceText(migrationBuilder, OldText, NewText);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => ReplaceText(migrationBuilder, NewText, OldText);

        // the seeder never updates a stored template, only this sentence is replaced so the edits of the admin stay
        private static void ReplaceText(MigrationBuilder migrationBuilder, string from, string to)
            => migrationBuilder.Sql($"""
                UPDATE "EmailTemplate" SET "Body" = REPLACE("Body", '{from}', '{to}') WHERE "Key" = 'BookingCancellation';
                """);
    }
}
