using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rise.Services.Billing;
using Rise.Shared.Common;
using Rise.Shared.Guests;

namespace Rise.Services.Guests;

/// <summary>turns the admin guest list into a pdf to print, only the contact details and the stays of each guest</summary>
public static class GuestListPdf
{
    // * free for a small company, set here so the tests do not depend on the startup of the server
    static GuestListPdf() => QuestPDF.Settings.License = LicenseType.Community;

    /// <summary>creates the pdf of the guests, Conflict when there is no guest to print</summary>
    /// <param name="guests">every guest of the search, not only one page</param>
    /// <param name="searchTerm">the search of the list, printed in the header so the paper says what it holds</param>
    public static Result<byte[]> Create(IReadOnlyList<GuestDto.Index> guests, string searchTerm)
    {
        // ! an empty page is useless on paper, the admin gets the reason instead
        if (guests.Count == 0)
            return Result.Conflict(string.IsNullOrWhiteSpace(searchTerm)
                ? "There are no guests to print."
                : "No guest matches this search, there is nothing to print.");

        // the day at the estate, not the day of the server, so the stay labels match the list page
        var printedOn = EstateClock.Today();

        return Result.Success(Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(text => text.FontSize(10));

            page.Header().PaddingBottom(15).Column(column =>
            {
                column.Item().Text(BillPdf.EstateName).FontSize(18).SemiBold();
                column.Item().Text("Guest list").FontSize(12);
                column.Item().Text($"Printed on {Date(printedOn)}, {guests.Count} guest{(guests.Count == 1 ? "" : "s")}");
                if (!string.IsNullOrWhiteSpace(searchTerm))
                    column.Item().Text($"Search: {searchTerm}");
            });

            page.Content().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(4);
                    columns.RelativeColumn(3);
                    columns.RelativeColumn();
                    columns.RelativeColumn(3);
                });

                // * the titles come back on every page of a long list
                table.Header(header =>
                {
                    foreach (var title in new[] { "Name", "E-mail", "Phone", "Stays", "Last stay" })
                        header.Cell().BorderBottom(1).PaddingBottom(4).Text(title).SemiBold();
                });

                foreach (var guest in guests)
                {
                    Cell(table, guest.IsStaying ? $"{guest.Name} (staying now)" : guest.Name);
                    Cell(table, guest.Email);
                    Cell(table, guest.Phone);
                    Cell(table, guest.StayCount.ToString(CultureInfo.InvariantCulture));
                    Cell(table, guest.LastCheckIn is { } checkIn && guest.LastCheckOut is { } checkOut
                        // * same words as the list page, an upcoming stay is no last stay
                        ? $"{guest.StayLabel(printedOn)}: {Date(checkIn)} – {Date(checkOut)}"
                        : "–");
                }
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).GeneratePdf());
    }

    private static void Cell(TableDescriptor table, string text)
        => table.Cell().BorderBottom(0.5f).PaddingVertical(3).Text(text);

    private static string Date(DateOnly date) => date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
}
