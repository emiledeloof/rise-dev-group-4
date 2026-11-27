using ClosedXML.Excel;
using Rise.Services.Bookings;
using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// builds a real file and opens it again, so the tests check what the admin sees in excel
/// </summary>
public class BookingMatrixExcelShould
{
    private static readonly DateOnly Start = new(2026, 12, 1);
    private const int Days = 10;

    private static BookingDto.MatrixBooking Booking(int id, string guest, int fromDay, int toDay, CellStatus status) => new()
    {
        Id = id,
        BookingNumber = $"20261101-SVM-00000{id}",
        GuestName = guest,
        CheckIn = Start.AddDays(fromDay),
        CheckOut = Start.AddDays(toDay),
        Adults = 2,
        Status = status,
    };

    private static BookingDto.MatrixRow Room(
        string number,
        BookingDto.MatrixBooking[]? bookings = null,
        BookingDto.MatrixClosure[]? closures = null) => new()
        {
            RoomId = int.Parse(number),
            RoomNumber = number,
            RoomName = "Double Room",
            Bookings = [.. bookings ?? []],
            Closures = [.. closures ?? []],
        };

    private static BookingResponse.Matrix Matrix(params BookingDto.MatrixRow[] rows) => new()
    {
        WindowStart = Start,
        WindowDays = Days,
        Rows = [.. rows],
    };

    private static XLWorkbook Open(BookingResponse.Matrix matrix)
        => new(new MemoryStream(BookingMatrixExcel.Create(matrix)));

    // the cell of a day of the period in the row of the n-th room, 0 based
    private static IXLCell DayCell(IXLWorksheet sheet, int room, int day)
        => sheet.Cell(BookingMatrixExcel.FirstRoomRow + room, BookingMatrixExcel.FirstDayColumn + day);

    [Fact]
    public void HaveTheMatrixBookingsAndClosuresSheets()
    {
        using var workbook = Open(Matrix(Room("101")));

        workbook.Worksheets.Select(x => x.Name).ShouldBe(
            [BookingMatrixExcel.MatrixSheet, BookingMatrixExcel.BookingsSheet, BookingMatrixExcel.ClosuresSheet]);
    }

    [Fact]
    public void ShowOneColumnPerDayOfThePeriod()
    {
        using var workbook = Open(Matrix(Room("101")));
        var sheet = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);

        var firstDay = sheet.Cell(BookingMatrixExcel.DateRow, BookingMatrixExcel.FirstDayColumn);
        var lastDay = sheet.Cell(BookingMatrixExcel.DateRow, BookingMatrixExcel.FirstDayColumn + Days - 1);

        firstDay.GetDateTime().ShouldBe(new DateTime(2026, 12, 1));
        lastDay.GetDateTime().ShouldBe(new DateTime(2026, 12, 10));
        sheet.Cell(BookingMatrixExcel.DayNameRow, BookingMatrixExcel.FirstDayColumn).GetString().ShouldBe("Tue");
        sheet.Cell(BookingMatrixExcel.DateRow, BookingMatrixExcel.FirstDayColumn + Days).IsEmpty().ShouldBeTrue();
    }

    [Fact]
    public void MergeTheNightsOfABookingUnderTheGuestName()
    {
        // arrives on the 3rd, leaves on the 6th: the nights of the 3rd, 4th and 5th
        using var workbook = Open(Matrix(Room("101", [Booking(1, "Anna Paid", 2, 5, CellStatus.Occupied)])));
        var sheet = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);

        var cell = DayCell(sheet, 0, 2);
        cell.GetString().ShouldBe("Anna Paid");
        cell.IsMerged().ShouldBeTrue();
        cell.MergedRange().ColumnCount().ShouldBe(3);
        cell.Style.Fill.BackgroundColor.ShouldBe(BookingMatrixExcel.Look(CellStatus.Occupied).Fill);
        cell.GetComment().Text.ShouldContain("20261101-SVM-000001");

        // the checkout day is free again
        DayCell(sheet, 0, 5).IsMerged().ShouldBeFalse();
        DayCell(sheet, 0, 5).Style.Fill.BackgroundColor.ShouldBe(BookingMatrixExcel.Look(CellStatus.Available).Fill);
    }

    [Fact]
    public void CutABookingAtTheEdgesOfThePeriod()
    {
        // started before the period and ends after it
        using var workbook = Open(Matrix(Room("101", [Booking(1, "Long Stay", -3, Days + 4, CellStatus.Settled)])));
        var sheet = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);

        var cell = DayCell(sheet, 0, 0);
        cell.GetString().ShouldBe("Long Stay");
        cell.MergedRange().ColumnCount().ShouldBe(Days);
    }

    [Fact]
    public void ShowTheReasonOfAClosure()
    {
        var closure = new BookingDto.MatrixClosure { Id = 1, From = Start.AddDays(1), To = Start.AddDays(2), Reason = "Painting" };
        using var workbook = Open(Matrix(Room("102", closures: [closure])));
        var sheet = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);

        // To is the last closed day, so both days are in the block
        var cell = DayCell(sheet, 0, 1);
        cell.GetString().ShouldBe("Painting");
        cell.MergedRange().ColumnCount().ShouldBe(2);
        cell.Style.Fill.BackgroundColor.ShouldBe(BookingMatrixExcel.Look(CellStatus.Closed).Fill);

        var closures = workbook.Worksheet(BookingMatrixExcel.ClosuresSheet);
        closures.Cell(2, 1).GetString().ShouldBe("102");
        closures.Cell(2, 5).GetString().ShouldBe("Painting");
    }

    [Fact]
    public void CountTheBookedRoomsOfEachDay()
    {
        using var workbook = Open(Matrix(
            Room("101", [Booking(1, "Anna", 0, 2, CellStatus.Occupied)]),
            Room("102", [Booking(2, "Bob", 1, 3, CellStatus.Temporary)])));
        var sheet = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);

        // 2 rooms, then a blank row, then the booked rooms and the occupancy
        var bookedRow = BookingMatrixExcel.FirstRoomRow + 2 + 1;
        sheet.Cell(bookedRow, 1).GetString().ShouldBe("Booked rooms");

        sheet.Cell(bookedRow, BookingMatrixExcel.FirstDayColumn + 0).GetDouble().ShouldBe(1);
        sheet.Cell(bookedRow, BookingMatrixExcel.FirstDayColumn + 1).GetDouble().ShouldBe(2);
        sheet.Cell(bookedRow, BookingMatrixExcel.FirstDayColumn + 3).GetDouble().ShouldBe(0);
        sheet.Cell(bookedRow + 1, BookingMatrixExcel.FirstDayColumn + 1).GetDouble().ShouldBe(1d);
        sheet.Cell(bookedRow + 1, BookingMatrixExcel.FirstDayColumn + 2).GetDouble().ShouldBe(0.5d);
    }

    [Fact]
    public void ListEachBookedRoomInTheBookingsSheet()
    {
        using var workbook = Open(Matrix(
            Room("101", [Booking(1, "Anna", 2, 5, CellStatus.Occupied)]),
            Room("102", [Booking(1, "Anna", 2, 5, CellStatus.Occupied)])));
        var sheet = workbook.Worksheet(BookingMatrixExcel.BookingsSheet);

        sheet.Cell(1, 1).GetString().ShouldBe("Booking number");
        sheet.Cell(2, 1).GetString().ShouldBe("20261101-SVM-000001");
        sheet.Cell(2, 2).GetString().ShouldBe("Occupied");
        sheet.Cell(2, 3).GetString().ShouldBe("Anna");
        sheet.Cell(2, 4).GetString().ShouldBe("101");
        sheet.Cell(2, 6).GetDateTime().ShouldBe(new DateTime(2026, 12, 3));
        sheet.Cell(2, 8).GetDouble().ShouldBe(3);
        sheet.Cell(2, 9).GetDouble().ShouldBe(2);
        sheet.Cell(3, 4).GetString().ShouldBe("102");
        sheet.Tables.Count().ShouldBe(1);
    }

    [Fact]
    public void KeepTheContactDetailsOfTheGuestOutOfTheFile()
    {
        using var workbook = Open(Matrix(Room("101", [Booking(1, "Anna", 2, 5, CellStatus.Occupied)])));

        var headers = workbook.Worksheet(BookingMatrixExcel.BookingsSheet).Row(1).CellsUsed().Select(x => x.GetString()).ToList();

        headers.ShouldNotContain(x => x.Contains("mail", StringComparison.OrdinalIgnoreCase)
                                      || x.Contains("phone", StringComparison.OrdinalIgnoreCase)
                                      || x.Contains("address", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuildAFileWithoutRooms()
    {
        using var workbook = Open(Matrix());

        workbook.Worksheet(BookingMatrixExcel.BookingsSheet).Tables.ShouldBeEmpty();
        workbook.Worksheet(BookingMatrixExcel.ClosuresSheet).Cell(1, 1).GetString().ShouldBe("Room");
    }

    [Fact]
    public void PreferAPaidBookingOverATemporaryOneOnTheSameDay()
    {
        var row = Room("101",
        [
            Booking(1, "Temp", 0, 4, CellStatus.Temporary),
            Booking(2, "Paid", 0, 2, CellStatus.Occupied),
        ]);

        var segments = BookingMatrixExcel.Segments(row, Start, Days);

        segments[0].Booking!.GuestName.ShouldBe("Paid");
        segments[0].Days.ShouldBe(2);
        // days never belong to 2 blocks, else excel refuses the merges
        segments.Zip(segments.Skip(1)).ShouldAllBe(x => x.First.FirstDay + x.First.Days <= x.Second.FirstDay);
    }

    [Fact]
    public void StopAClosureAtABookedDay()
    {
        var closure = new BookingDto.MatrixClosure { Id = 1, From = Start, To = Start.AddDays(5) };
        var row = Room("101", [Booking(1, "Anna", 3, 5, CellStatus.Occupied)], [closure]);

        var segments = BookingMatrixExcel.Segments(row, Start, Days);

        segments.Select(x => (x.FirstDay, x.Days, x.Status)).ShouldBe(
        [
            (0, 3, CellStatus.Closed),
            (3, 2, CellStatus.Occupied),
            (5, 1, CellStatus.Closed),
        ]);
    }

    [Fact]
    public void LeaveOutTheUntickedSheets()
    {
        var options = new BookingRequest.MatrixExport { IncludeGrid = false, IncludeClosures = false };

        using var workbook = new XLWorkbook(new MemoryStream(BookingMatrixExcel.Create(Matrix(Room("101")), options)));

        workbook.Worksheets.Select(x => x.Name).ShouldBe([BookingMatrixExcel.BookingsSheet]);
    }

    [Fact]
    public void LeaveOutTheBookingsOfAnUntickedStatus()
    {
        var options = new BookingRequest.MatrixExport { IncludeTemporary = false };
        var matrix = Matrix(Room("101",
        [
            Booking(1, "Anna Paid", 0, 2, CellStatus.Occupied),
            Booking(2, "Bob Unpaid", 4, 6, CellStatus.Temporary),
        ]));

        using var workbook = new XLWorkbook(new MemoryStream(BookingMatrixExcel.Create(matrix, options)));
        var grid = workbook.Worksheet(BookingMatrixExcel.MatrixSheet);
        var list = workbook.Worksheet(BookingMatrixExcel.BookingsSheet);

        // the unpaid booking is gone from the grid, the totals and the list
        DayCell(grid, 0, 4).IsEmpty().ShouldBeTrue();
        DayCell(grid, 0, 4).Style.Fill.BackgroundColor.ShouldBe(BookingMatrixExcel.Look(CellStatus.Available).Fill);
        grid.Cell(BookingMatrixExcel.FirstRoomRow + 2, BookingMatrixExcel.FirstDayColumn + 4).GetDouble().ShouldBe(0);
        list.Cell(2, 3).GetString().ShouldBe("Anna Paid");
        list.Cell(3, 3).IsEmpty().ShouldBeTrue();
        // and the file says so
        grid.Cell(2, 1).GetString().ShouldEndWith("Statuses: Occupied, Settled");
    }

    [Fact]
    public void SayNothingAboutStatusesWhenAllAreIn()
    {
        using var workbook = Open(Matrix(Room("101")));

        workbook.Worksheet(BookingMatrixExcel.MatrixSheet).Cell(2, 1).GetString().ShouldNotContain("Statuses");
    }

    [Fact]
    public void PrintOnLandscapePages()
    {
        using var workbook = Open(Matrix(Room("101")));

        workbook.Worksheet(BookingMatrixExcel.MatrixSheet).PageSetup.PageOrientation.ShouldBe(XLPageOrientation.Landscape);
    }
}
