using System.Globalization;
using ClosedXML.Excel;
using Rise.Shared.Bookings;

namespace Rise.Services.Bookings;

/// <summary>
/// turns the booking matrix into an excel file, same rooms, bookings and colours as the matrix page,
/// with a sheet of the bookings and a sheet of the closures for the details
/// ! only the name of the guest goes in the file, a file leaves the app so no email, phone or address
/// </summary>
public static class BookingMatrixExcel
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public const string MatrixSheet = "Matrix";
    public const string BookingsSheet = "Bookings";
    public const string ClosuresSheet = "Closures";

    private const string EstateName = "Stazzu La Vigna di Maria";

    // matrix sheet: title on row 1, period on row 2, day names on row 3, dates on row 4, the rooms below
    public const int DayNameRow = 3;
    public const int DateRow = 4;
    public const int FirstRoomRow = 5;
    public const int RoomNumberColumn = 1;
    public const int RoomTypeColumn = 2;
    public const int FirstDayColumn = 3;

    // the day names stay english like the rest of the admin
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    // same colours as the legend of the matrix page, the color-mix ones are worked out on white
    private static readonly XLColor AvailableFill = XLColor.FromHtml("#E2E4DD");
    private static readonly XLColor GridBorder = XLColor.FromHtml("#D0D0D0");
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#4B5636");
    private static readonly XLColor White = XLColor.White;

    /// <summary>
    /// background, text colour and label of a status, the same in the grid, the legend and the bookings sheet
    /// </summary>
    public static (XLColor Fill, XLColor Text, string Label) Look(CellStatus status) => status switch
    {
        CellStatus.Occupied => (XLColor.FromHtml("#FAE5B6"), XLColor.FromHtml("#2B2B2B"), "Occupied"),
        CellStatus.Temporary => (XLColor.FromHtml("#EDE5D1"), XLColor.FromHtml("#A67C1A"), "Temporary"),
        CellStatus.Settled => (XLColor.FromHtml("#5E6B43"), White, "Settled"),
        CellStatus.Closed => (XLColor.FromHtml("#FDE8E8"), XLColor.FromHtml("#E02424"), "Closed"),
        _ => (AvailableFill, XLColor.FromHtml("#4B5636"), "Available"),
    };

    /// <summary>
    /// days of one room row that show the same thing, one merged block in the grid
    /// </summary>
    /// <param name="FirstDay">index of the first day in the period, 0 is the first column of days</param>
    /// <param name="Days">how many days the block covers, at least 1</param>
    public sealed record Segment(
        int FirstDay,
        int Days,
        CellStatus Status,
        BookingDto.MatrixBooking? Booking,
        BookingDto.MatrixClosure? Closure);

    /// <summary>
    /// creates the excel file of the matrix, returns the bytes of the file
    /// </summary>
    /// <param name="matrix">the matrix of the period, its window is the period of the file</param>
    /// <param name="options">the sheets and the statuses picked by the admin, everything when null,
    /// its dates are not used, the window of the matrix is the period</param>
    public static byte[] Create(BookingResponse.Matrix matrix, BookingRequest.MatrixExport? options = null)
    {
        options ??= new BookingRequest.MatrixExport();
        // filtered once here, so the grid, the totals and the list always show the same bookings
        var shown = Filter(matrix, options);

        using var workbook = new XLWorkbook();

        if (options.IncludeGrid)
            AddMatrixSheet(workbook, shown, StatusNote(options));
        if (options.IncludeBookings)
            AddBookingsSheet(workbook, shown);
        if (options.IncludeClosures)
            AddClosuresSheet(workbook, shown);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// the matrix without the bookings of the unticked statuses, the rooms and the closures stay
    /// </summary>
    public static BookingResponse.Matrix Filter(BookingResponse.Matrix matrix, BookingRequest.MatrixExport options) => new()
    {
        WindowStart = matrix.WindowStart,
        WindowDays = matrix.WindowDays,
        Rows = matrix.Rows.Select(row => new BookingDto.MatrixRow
        {
            RoomId = row.RoomId,
            RoomNumber = row.RoomNumber,
            RoomName = row.RoomName,
            Bookings = row.Bookings.Where(x => options.Shows(x.Status)).ToList(),
            Closures = row.Closures,
        }).ToList(),
    };

    /// <summary>
    /// the statuses in the file when some are left out, null when all of them are in,
    /// so a printed grid never looks emptier than the hotel really is without saying why
    /// </summary>
    private static string? StatusNote(BookingRequest.MatrixExport options)
    {
        CellStatus[] statuses = [CellStatus.Occupied, CellStatus.Temporary, CellStatus.Settled];
        var shown = statuses.Where(options.Shows).Select(x => Look(x).Label).ToList();
        return shown.Count == statuses.Length ? null : $"Statuses: {string.Join(", ", shown)}";
    }

    /// <summary>
    /// cuts the period of one room into blocks, a day belongs to one block at most so two merges never overlap,
    /// the free days are not in a block
    /// a paid or settled booking wins over a temporary one on the same day, like the matrix page,
    /// and a booking wins over a closure
    /// </summary>
    public static List<Segment> Segments(BookingDto.MatrixRow row, DateOnly windowStart, int windowDays)
    {
        var segments = new List<Segment>();
        var day = 0;

        while (day < windowDays)
        {
            var date = windowStart.AddDays(day);

            var booking = BookingOn(row, date);
            if (booking is not null)
            {
                // the guest leaves on the checkout day, so the last night is the day before
                var end = Math.Min(windowDays, booking.CheckOut.DayNumber - windowStart.DayNumber);
                segments.Add(new Segment(day, end - day, booking.Status, booking, null));
                day = end;
                continue;
            }

            var closure = row.Closures.FirstOrDefault(x => x.From <= date && x.To >= date);
            if (closure is not null)
            {
                // To is the last closed day, the block stops early at a booked day
                var end = day + 1;
                while (end < windowDays
                       && windowStart.AddDays(end) <= closure.To
                       && BookingOn(row, windowStart.AddDays(end)) is null)
                {
                    end++;
                }

                segments.Add(new Segment(day, end - day, CellStatus.Closed, null, closure));
                day = end;
                continue;
            }

            day++;
        }

        return segments;
    }

    private static BookingDto.MatrixBooking? BookingOn(BookingDto.MatrixRow row, DateOnly date)
        => row.Bookings.FirstOrDefault(x => x.Status is CellStatus.Settled or CellStatus.Occupied && x.CheckIn <= date && x.CheckOut > date)
           ?? row.Bookings.FirstOrDefault(x => x.Status == CellStatus.Temporary && x.CheckIn <= date && x.CheckOut > date);

    private static void AddMatrixSheet(XLWorkbook workbook, BookingResponse.Matrix matrix, string? statusNote)
    {
        var sheet = workbook.Worksheets.Add(MatrixSheet);
        var days = matrix.WindowDays;
        var lastDayColumn = FirstDayColumn + days - 1;
        var lastDay = matrix.WindowStart.AddDays(days - 1);

        sheet.Cell(1, 1).Value = $"Booking matrix – {EstateName}";
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        var period = $"{matrix.WindowStart.ToString("d MMMM yyyy", English)} – {lastDay.ToString("d MMMM yyyy", English)}";
        sheet.Cell(2, 1).Value = statusNote is null ? period : $"{period} · {statusNote}";

        // header: room and type over the 2 header rows, then the day name above the date of each day
        sheet.Range(DayNameRow, RoomNumberColumn, DateRow, RoomNumberColumn).Merge().Value = "Room";
        sheet.Range(DayNameRow, RoomTypeColumn, DateRow, RoomTypeColumn).Merge().Value = "Type";
        for (var i = 0; i < days; i++)
        {
            var date = matrix.WindowStart.AddDays(i);
            sheet.Cell(DayNameRow, FirstDayColumn + i).Value = date.ToString("ddd", English);
            // a real date, so excel can sort and filter on it
            sheet.Cell(DateRow, FirstDayColumn + i).Value = date.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(DateRow, FirstDayColumn + i).Style.NumberFormat.Format = "dd/MM";
        }

        var header = sheet.Range(DayNameRow, RoomNumberColumn, DateRow, lastDayColumn);
        header.Style.Fill.SetBackgroundColor(HeaderFill)
            .Font.SetFontColor(White).Font.SetBold()
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
            .Alignment.SetVertical(XLAlignmentVerticalValues.Center);

        var rowNumber = FirstRoomRow;
        foreach (var row in matrix.Rows)
        {
            sheet.Cell(rowNumber, RoomNumberColumn).Value = row.RoomNumber;
            sheet.Cell(rowNumber, RoomTypeColumn).Value = row.RoomName;

            // every day is free until a block covers it
            var dayCells = sheet.Range(rowNumber, FirstDayColumn, rowNumber, lastDayColumn);
            dayCells.Style.Fill.SetBackgroundColor(AvailableFill);

            foreach (var segment in Segments(row, matrix.WindowStart, days))
            {
                WriteSegment(sheet, rowNumber, segment);
            }

            rowNumber++;
        }

        var lastRoomRow = rowNumber - 1;
        if (matrix.Rows.Count > 0)
        {
            var grid = sheet.Range(FirstRoomRow, RoomNumberColumn, lastRoomRow, lastDayColumn);
            grid.Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorderColor(GridBorder)
                .Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(GridBorder);
            sheet.Range(FirstRoomRow, RoomNumberColumn, lastRoomRow, RoomTypeColumn).Style.Font.SetBold();
        }

        rowNumber = AddOccupancyRows(sheet, matrix, rowNumber + 1);
        AddLegend(sheet, rowNumber + 1);

        sheet.Column(RoomNumberColumn).Width = 8;
        sheet.Column(RoomTypeColumn).Width = 24;
        sheet.Columns(FirstDayColumn, lastDayColumn).Width = 11;

        // the rooms and the dates stay visible while scrolling
        sheet.SheetView.Freeze(DateRow, RoomTypeColumn);

        // printed on landscape A4, one page wide, the header on each page
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(DayNameRow, DateRow);
    }

    private static void WriteSegment(IXLWorksheet sheet, int rowNumber, Segment segment)
    {
        var firstColumn = FirstDayColumn + segment.FirstDay;
        var range = sheet.Range(rowNumber, firstColumn, rowNumber, firstColumn + segment.Days - 1);
        if (segment.Days > 1)
            range.Merge();

        var (fill, text, label) = Look(segment.Status);
        range.Style.Fill.SetBackgroundColor(fill)
            .Font.SetFontColor(text)
            .Alignment.SetVertical(XLAlignmentVerticalValues.Center);

        var cell = sheet.Cell(rowNumber, firstColumn);
        if (segment.Booking is { } booking)
        {
            cell.Value = booking.GuestName;
            // the details on hover, the bookings sheet has them as columns
            cell.CreateComment()
                .AddText($"{booking.BookingNumber}{Environment.NewLine}"
                         + $"{booking.CheckIn:dd/MM/yyyy} – {booking.CheckOut:dd/MM/yyyy}{Environment.NewLine}"
                         + $"{booking.Adults} adult(s), {label}");

            // a temporary booking has a dashed border on the page too
            if (segment.Status == CellStatus.Temporary)
                range.Style.Border.SetOutsideBorder(XLBorderStyleValues.Dashed).Border.SetOutsideBorderColor(text);
        }
        else if (segment.Closure is { } closure)
        {
            cell.Value = string.IsNullOrWhiteSpace(closure.Reason) ? label : closure.Reason;
        }
    }

    /// <summary>
    /// the booked rooms and the occupancy of each day under the grid, a closed room is not booked
    /// </summary>
    /// <returns>the last row written</returns>
    private static int AddOccupancyRows(IXLWorksheet sheet, BookingResponse.Matrix matrix, int rowNumber)
    {
        var bookedRow = rowNumber;
        var occupancyRow = rowNumber + 1;

        sheet.Range(bookedRow, RoomNumberColumn, bookedRow, RoomTypeColumn).Merge().Value = "Booked rooms";
        sheet.Range(occupancyRow, RoomNumberColumn, occupancyRow, RoomTypeColumn).Merge().Value = "Occupancy";

        for (var i = 0; i < matrix.WindowDays; i++)
        {
            var date = matrix.WindowStart.AddDays(i);
            var booked = matrix.Rows.Count(row => BookingOn(row, date) is not null);

            sheet.Cell(bookedRow, FirstDayColumn + i).Value = booked;
            // a fraction with a % format, so excel can still compute with it
            sheet.Cell(occupancyRow, FirstDayColumn + i).Value = matrix.Rows.Count == 0 ? 0d : (double)booked / matrix.Rows.Count;
            sheet.Cell(occupancyRow, FirstDayColumn + i).Style.NumberFormat.Format = "0%";
        }

        var totals = sheet.Range(bookedRow, RoomNumberColumn, occupancyRow, FirstDayColumn + matrix.WindowDays - 1);
        totals.Style.Font.SetBold()
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
            .Border.SetTopBorder(XLBorderStyleValues.Thin);

        return occupancyRow;
    }

    private static void AddLegend(IXLWorksheet sheet, int rowNumber)
    {
        sheet.Cell(rowNumber, RoomNumberColumn).Value = "Legend";
        sheet.Cell(rowNumber, RoomNumberColumn).Style.Font.SetBold();

        CellStatus[] statuses = [CellStatus.Available, CellStatus.Occupied, CellStatus.Temporary, CellStatus.Settled, CellStatus.Closed];
        string[] meanings = ["free", "paid", "not paid yet", "bill closed", "room closed"];

        for (var i = 0; i < statuses.Length; i++)
        {
            var (fill, text, label) = Look(statuses[i]);
            var cell = sheet.Cell(rowNumber, RoomTypeColumn + i);
            cell.Value = $"{label} ({meanings[i]})";
            cell.Style.Fill.SetBackgroundColor(fill).Font.SetFontColor(text);
        }
    }

    private static void AddBookingsSheet(XLWorkbook workbook, BookingResponse.Matrix matrix)
    {
        var sheet = workbook.Worksheets.Add(BookingsSheet);
        string[] headers = ["Booking number", "Status", "Guest", "Room", "Room type", "Check-in", "Check-out", "Nights", "Adults"];
        WriteHeaders(sheet, headers);

        // one line per booked room, a booking of 2 rooms takes 2 lines like in the grid
        var lines = matrix.Rows
            .SelectMany(row => row.Bookings.Select(booking => (Row: row, Booking: booking)))
            .OrderBy(x => x.Booking.CheckIn)
            .ThenBy(x => x.Booking.BookingNumber)
            .ThenBy(x => x.Row.RoomNumber)
            .ToList();

        var rowNumber = 2;
        foreach (var (row, booking) in lines)
        {
            var (fill, text, label) = Look(booking.Status);

            sheet.Cell(rowNumber, 1).Value = booking.BookingNumber;
            sheet.Cell(rowNumber, 2).Value = label;
            sheet.Cell(rowNumber, 2).Style.Fill.SetBackgroundColor(fill).Font.SetFontColor(text);
            sheet.Cell(rowNumber, 3).Value = booking.GuestName;
            sheet.Cell(rowNumber, 4).Value = row.RoomNumber;
            sheet.Cell(rowNumber, 5).Value = row.RoomName;
            // the real dates of the stay, even when it starts before or ends after the period
            sheet.Cell(rowNumber, 6).Value = booking.CheckIn.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(rowNumber, 7).Value = booking.CheckOut.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(rowNumber, 8).Value = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
            sheet.Cell(rowNumber, 9).Value = booking.Adults;
            rowNumber++;
        }

        sheet.Columns(6, 7).Style.NumberFormat.Format = "dd/MM/yyyy";
        FinishList(sheet, headers.Length, lines.Count, "BookingsTable", [20, 12, 28, 8, 24, 12, 12, 8, 8]);
    }

    private static void AddClosuresSheet(XLWorkbook workbook, BookingResponse.Matrix matrix)
    {
        var sheet = workbook.Worksheets.Add(ClosuresSheet);
        string[] headers = ["Room", "Room type", "From", "To", "Reason"];
        WriteHeaders(sheet, headers);

        var lines = matrix.Rows
            .SelectMany(row => row.Closures.Select(closure => (Row: row, Closure: closure)))
            .OrderBy(x => x.Closure.From)
            .ThenBy(x => x.Row.RoomNumber)
            .ToList();

        var rowNumber = 2;
        foreach (var (row, closure) in lines)
        {
            sheet.Cell(rowNumber, 1).Value = row.RoomNumber;
            sheet.Cell(rowNumber, 2).Value = row.RoomName;
            sheet.Cell(rowNumber, 3).Value = closure.From.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(rowNumber, 4).Value = closure.To.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(rowNumber, 5).Value = closure.Reason ?? string.Empty;
            rowNumber++;
        }

        sheet.Columns(3, 4).Style.NumberFormat.Format = "dd/MM/yyyy";
        FinishList(sheet, headers.Length, lines.Count, "ClosuresTable", [8, 24, 12, 12, 40]);
    }

    private static void WriteHeaders(IXLWorksheet sheet, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }
    }

    /// <summary>
    /// turns the list into an excel table with filters, an empty list keeps a plain bold header
    /// </summary>
    private static void FinishList(IXLWorksheet sheet, int columns, int lines, string tableName, int[] widths)
    {
        if (lines > 0)
        {
            var table = sheet.Range(1, 1, lines + 1, columns).CreateTable(tableName);
            table.Theme = XLTableTheme.TableStyleLight9;
        }
        else
        {
            sheet.Range(1, 1, 1, columns).Style.Font.SetBold();
        }

        for (var i = 0; i < widths.Length; i++)
        {
            sheet.Column(i + 1).Width = widths[i];
        }

        sheet.SheetView.FreezeRows(1);
    }
}
