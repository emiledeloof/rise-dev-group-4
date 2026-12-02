using ClosedXML.Excel;
using Rise.Services.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Guests;

namespace Rise.Services.Guests;

/// <summary>
/// turns the admin guest list into an excel file, one line per guest with the same columns as the list page
/// ! the contact details are the point of this file, only admins get it and it holds no address or remarks
/// </summary>
public static class GuestListExcel
{
    public const string Sheet = "Guests";

    private static readonly string[] Headers = ["Name", "E-mail", "Phone", "Stays", "Latest stay", "Check-in", "Check-out"];

    /// <summary>creates the excel file of the guests, Conflict when there is no guest to export</summary>
    /// <param name="guests">every guest of the search, not only one page</param>
    /// <param name="searchTerm">the search of the list, only used in the reason of an empty export</param>
    public static Result<byte[]> Create(IReadOnlyList<GuestDto.Index> guests, string searchTerm)
    {
        // ! an empty file is useless, the admin gets the reason instead
        if (guests.Count == 0)
            return Result.Conflict(string.IsNullOrWhiteSpace(searchTerm)
                ? "There are no guests to export."
                : "No guest matches this search, there is nothing to export.");

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(Sheet);

        for (var i = 0; i < Headers.Length; i++)
            sheet.Cell(1, i + 1).Value = Headers[i];

        // the day at the estate, not the day of the server, so the stay labels match the list page
        var today = EstateClock.Today();
        var rowNumber = 2;
        foreach (var guest in guests)
        {
            sheet.Cell(rowNumber, 1).Value = guest.Name;
            sheet.Cell(rowNumber, 2).Value = guest.Email;
            // * text, so excel keeps the + and the spaces of the number
            sheet.Cell(rowNumber, 3).SetValue(guest.Phone);
            sheet.Cell(rowNumber, 4).Value = guest.StayCount;
            // real dates, so the admin can sort and filter on them
            if (guest.LastCheckIn is { } checkIn && guest.LastCheckOut is { } checkOut)
            {
                // * same words as the list page and the pdf, an upcoming stay is no last stay
                sheet.Cell(rowNumber, 5).Value = guest.StayLabel(today);
                sheet.Cell(rowNumber, 6).Value = checkIn.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(rowNumber, 7).Value = checkOut.ToDateTime(TimeOnly.MinValue);
            }
            rowNumber++;
        }

        sheet.Columns(6, 7).Style.NumberFormat.Format = "dd/MM/yyyy";

        // same table style as the bookings sheet of the matrix export, with filters on every column
        sheet.Range(1, 1, guests.Count + 1, Headers.Length).CreateTable("GuestsTable").Theme = XLTableTheme.TableStyleLight9;
        int[] widths = [28, 32, 20, 8, 14, 12, 12];
        for (var i = 0; i < widths.Length; i++)
            sheet.Column(i + 1).Width = widths[i];
        sheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Result.Success(stream.ToArray());
    }

    /// <summary>the content type of an xlsx file, same as the matrix export</summary>
    public const string ContentType = BookingMatrixExcel.ContentType;
}
