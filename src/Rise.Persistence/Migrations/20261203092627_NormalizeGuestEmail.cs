using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rise.Persistence.Migrations
{
    /// <summary>
    /// One email = one guest, whatever the capitals. See Guest.NormalizeEmail for the why (GDPR access and erasure
    /// must find every booking of a person from their email).
    /// <para>
    /// Before this migration the email was stored as typed, so "Jan@Example.com" and "jan@example.com" could be two
    /// guests (the unique index compares with case). Up, in this order:
    /// 1. merges those duplicates into one guest: the bookings of the newer rows move to the guest we keep,
    ///    then the newer rows are deleted;
    /// 2. stores every email trimmed and in lower case;
    /// 3. adds a check so the database refuses an email that is not in lower case from now on.
    /// </para>
    /// <para>
    /// Which guest is kept: the one that is not soft-deleted, then the oldest (CreatedAt, then Id). That is the same
    /// rule as the booking form, where the first details of an email win and an anonymous booking never changes them.
    /// The details of the newer rows are not copied: we cannot know which ones are right, and a newer row may have
    /// been typed by someone else with that email.
    /// </para>
    /// <para>
    /// What it changes for the admin: a booking that moved shows the name and address of the kept guest. A settled
    /// bill does not change, it reads its own copy (Booking.BilledName, BilledAddress*), kept for accounting.
    /// An erased guest is never merged: its email is deleted-{id}@deleted.invalid, unique and already in lower case.
    /// </para>
    /// <para>
    /// ! the rows are deleted for real (not IsDeleted = true): a soft-deleted duplicate would keep its personal data
    /// and its email would still block the unique index. Nothing else references Guest, only Booking.GuestId.
    /// </para>
    /// <para>
    /// ! Down only drops the check, a merge cannot be undone. Run the query in the PR description first to see how
    /// many guests would be merged on staging and production.
    /// </para>
    /// </summary>
    public partial class NormalizeGuestEmail : Migration
    {
        // one row per guest with the guest it becomes, the same key as Guest.NormalizeEmail (trim + lower)
        private const string GuestToKeep = """
            SELECT "Id",
                   first_value("Id") OVER (
                       PARTITION BY lower(btrim("Email"))
                       ORDER BY "IsDeleted", "CreatedAt", "Id") AS "KeepId"
            FROM "Guest"
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1a. the bookings of a duplicate now belong to the guest we keep
            migrationBuilder.Sql($"""
                UPDATE "Booking" AS b
                SET "GuestId" = g."KeepId", "UpdatedAt" = CURRENT_TIMESTAMP
                FROM ({GuestToKeep}) AS g
                WHERE b."GuestId" = g."Id" AND g."Id" <> g."KeepId";
                """);

            // 1b. the duplicate has no booking left, it goes with its personal data
            migrationBuilder.Sql($"""
                DELETE FROM "Guest" AS d
                USING ({GuestToKeep}) AS g
                WHERE d."Id" = g."Id" AND g."Id" <> g."KeepId";
                """);

            // 2. same form as Guest.NormalizeEmail, no duplicate is left so the unique index cannot fail
            migrationBuilder.Sql("""
                UPDATE "Guest"
                SET "Email" = lower(btrim("Email")), "UpdatedAt" = CURRENT_TIMESTAMP
                WHERE "Email" <> lower(btrim("Email"));
                """);

            // 3. from now on the database itself refuses an email with capitals
            migrationBuilder.AddCheckConstraint(
                name: "CK_Guest_Email_LowerCase",
                table: "Guest",
                sql: "\"Email\" = lower(\"Email\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // only the check, the merged guests and the old capitals cannot come back
            migrationBuilder.DropCheckConstraint(
                name: "CK_Guest_Email_LowerCase",
                table: "Guest");
        }
    }
}
