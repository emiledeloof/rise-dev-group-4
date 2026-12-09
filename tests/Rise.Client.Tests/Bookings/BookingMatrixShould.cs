using Ardalis.Result;
using Rise.Client.Pages;
using Rise.Shared.Bookings;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Bookings;

public class BookingMatrixShould : BunitContext
{
    private readonly FakeBookingAdminService _bookingService = new();

    public BookingMatrixShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBookingAdminService>(_bookingService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    // ──────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────

    private static DateOnly WindowStart => DateOnly.FromDateTime(DateTime.Today).AddDays(-1);

    private BookingResponse.Matrix SingleRoomMatrix(
        string roomName,
        BookingDto.MatrixBooking[]? bookings = null)
    {
        return new BookingResponse.Matrix
        {
            WindowStart = WindowStart,
            WindowDays = 16,
            Rows =
            [
                new BookingDto.MatrixRow
                {
                    RoomId = 1,
                    RoomNumber = "101",
                    RoomName = roomName,
                    Bookings = [.. bookings ?? []],
                    Closures = [],
                },
            ],
        };
    }

    // ──────────────────────────────────────────────
    // AC1 – status-based colour coding
    // ──────────────────────────────────────────────

    [Fact]
    public void ShowOccupiedCellForPaidBooking()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Suite",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 1,
                    BookingNumber = "20261001-SVM-000001",
                    GuestName = "Anna Paid",
                    CheckIn = WindowStart.AddDays(1),
                    CheckOut = WindowStart.AddDays(4),
                    Status = CellStatus.Occupied,
                },
            ]));

        var cut = Render<BookingMatrix>();

        var occupiedCells = cut.FindAll(".matrix-cell-occupied");
        occupiedCells.Count.ShouldBe(1);
        occupiedCells[0].QuerySelector(".cell-guest-name")!.TextContent.ShouldBe("Anna Paid");
    }

    [Fact]
    public void ShowTemporaryCellForPendingBooking()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Studio",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 2,
                    BookingNumber = "20261001-SVM-000002",
                    GuestName = "Bob Pending",
                    CheckIn = WindowStart.AddDays(2),
                    CheckOut = WindowStart.AddDays(5),
                    Status = CellStatus.Temporary,
                },
            ]));

        var cut = Render<BookingMatrix>();

        var tempCells = cut.FindAll(".matrix-cell-temporary");
        tempCells.Count.ShouldBe(1);
        tempCells[0].QuerySelector(".cell-guest-name")!.TextContent.ShouldBe("Bob Pending");
        cut.FindAll(".matrix-cell-occupied").Count.ShouldBe(0);
    }

    [Fact]
    public void ShowAvailableCellsWhenNoBookingsOverlapWindow()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Deluxe"));

        var cut = Render<BookingMatrix>();

        // All 16 days should collapse into a single available span
        var availableCells = cut.FindAll(".matrix-cell-available");
        availableCells.Count.ShouldBeGreaterThan(0);
        cut.FindAll(".matrix-cell-occupied").Count.ShouldBe(0);
        cut.FindAll(".matrix-cell-temporary").Count.ShouldBe(0);
    }

    [Fact]
    public void OccupiedAndTemporaryCoexistInSameRow()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Double",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 3,
                    BookingNumber = "20261001-SVM-000003",
                    GuestName = "Carol Paid",
                    CheckIn = WindowStart.AddDays(1),
                    CheckOut = WindowStart.AddDays(4),
                    Status = CellStatus.Occupied,
                },
                new BookingDto.MatrixBooking
                {
                    Id = 4,
                    BookingNumber = "20261001-SVM-000004",
                    GuestName = "Dave Pending",
                    CheckIn = WindowStart.AddDays(6),
                    CheckOut = WindowStart.AddDays(9),
                    Status = CellStatus.Temporary,
                },
            ]));

        var cut = Render<BookingMatrix>();

        cut.FindAll(".matrix-cell-occupied").Count.ShouldBe(1);
        cut.FindAll(".matrix-cell-temporary").Count.ShouldBe(1);
        cut.FindAll(".matrix-cell-available").Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void LegendDisplaysAllStatuses()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Standard"));

        var cut = Render<BookingMatrix>();

        cut.Find(".legend-chip.available").TextContent.ShouldBe("Available");
        cut.Find(".legend-chip.occupied").TextContent.ShouldBe("Occupied");
        cut.Find(".legend-chip.temporary").TextContent.ShouldBe("Temporary");
        cut.Find(".legend-chip.settled").TextContent.ShouldBe("Settled");
    }

    [Fact]
    public void ShowSettledCellForASettledBooking()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Suite",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 1,
                    BookingNumber = "20261001-SVM-000001",
                    GuestName = "Anna Settled",
                    CheckIn = WindowStart.AddDays(1),
                    CheckOut = WindowStart.AddDays(4),
                    Status = CellStatus.Settled,
                },
            ]));

        var cut = Render<BookingMatrix>();

        cut.Find(".matrix-cell-settled .cell-guest-name").TextContent.ShouldBe("Anna Settled");
        cut.FindAll(".matrix-cell-occupied").ShouldBeEmpty();
    }

    // ──────────────────────────────────────────────
    // AC2 – empty state
    // ──────────────────────────────────────────────

    [Fact]
    public void ShowsEmptyStateWhenNoRoomsAreConfigured()
    {
        _bookingService.MatrixAnswer = Result.Success(new BookingResponse.Matrix
        {
            WindowStart = WindowStart,
            WindowDays = 16,
            Rows = [],
        });

        var cut = Render<BookingMatrix>();

        cut.Find(".matrix-empty-state").ShouldNotBeNull();
        cut.Find(".empty-state-title").TextContent.ShouldBe("No rooms found");
        // The grid must not be rendered
        cut.FindAll(".matrix-grid").Count.ShouldBe(0);
    }

    // ──────────────────────────────────────────────
    // Hover Popup
    // ──────────────────────────────────────────────

    [Fact]
    public void ShowPopupOnMouseEnterBookingCellAndHideOnMouseLeave()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Suite",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 7,
                    BookingNumber = "20261001-SVM-000001",
                    GuestName = "Anna Paid",
                    CheckIn = WindowStart.AddDays(1),
                    CheckOut = WindowStart.AddDays(4),
                    Status = CellStatus.Occupied,
                },
            ]));
        _bookingService.AdminDetailAnswer = Result.Success(TestAdminDetails.Full());

        var cut = Render<BookingMatrix>();

        // Initially popup is hidden
        cut.FindAll(".booking-popup").Count.ShouldBe(0);

        // Hover over the booking cell
        var bookingCell = cut.Find(".matrix-cell-occupied");
        bookingCell.MouseEnter(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { ClientX = 120, ClientY = 220 });

        // Popup should now be rendered with details
        cut.Find(".booking-popup").ShouldNotBeNull();
        cut.Find(".popup-booking-number").TextContent.ShouldBe("20261004-SVM-000007");

        // Leave hover
        bookingCell.MouseLeave();

        // Popup is hidden again
        cut.FindAll(".booking-popup").Count.ShouldBe(0);
    }

    [Fact]
    public void BookingCellLinksToAdminBookingDetails()
    {
        _bookingService.MatrixAnswer = Result.Success(SingleRoomMatrix("Suite",
            bookings:
            [
                new BookingDto.MatrixBooking
                {
                    Id = 42,
                    BookingNumber = "20261001-SVM-000042",
                    GuestName = "Anna Paid",
                    CheckIn = WindowStart.AddDays(1),
                    CheckOut = WindowStart.AddDays(4),
                    Status = CellStatus.Occupied,
                },
            ]));

        var cut = Render<BookingMatrix>();

        var bookingCell = cut.Find(".matrix-cell-occupied");
        bookingCell.TagName.ShouldBe("A", StringCompareShould.IgnoreCase);
        bookingCell.GetAttribute("href").ShouldBe("admin/bookings/42");
    }

    [Fact]
    public void JumpToThePickedDate()
    {
        var cut = Render<BookingMatrix>();

        cut.Find(".matrix-jump-date").Change("2027-03-10");

        // the picked day comes 2nd, the window starts the day before
        cut.Find(".matrix-window-box").TextContent.ShouldBe($"{new DateOnly(2027, 3, 9):d MMM} – {new DateOnly(2027, 3, 24):d MMM yyyy}");
    }

    [Fact]
    public void GoBackToTodayAfterAJump()
    {
        var cut = Render<BookingMatrix>();
        cut.Find(".matrix-jump-date").Change("2027-03-10");

        cut.Find(".matrix-today-btn").Click();

        cut.Find(".matrix-window-box").TextContent.ShouldBe($"{WindowStart:d MMM} – {WindowStart.AddDays(15):d MMM yyyy}");
    }

    // ──────────────────────────────────────────────
    // Excel export
    // ──────────────────────────────────────────────

    private static string ExcelUrl(DateOnly from, DateOnly to)
        => $"/api/bookings/matrix/excel{new BookingRequest.MatrixExport { From = from, To = to }}";

    private IRenderedComponent<BookingMatrix> RenderWithExportOpen()
    {
        var cut = Render<BookingMatrix>();
        cut.Find(".matrix-export-open").Click();
        return cut;
    }

    [Fact]
    public void OpenTheExportOptionsOnTheButton()
    {
        var cut = Render<BookingMatrix>();
        cut.FindAll(".matrix-export-panel").ShouldBeEmpty();

        cut.Find(".matrix-export-open").Click();

        cut.Find("#matrix-export-heading").TextContent.ShouldBe("Export to Excel");
    }

    [Fact]
    public void ExportTheVisibleDaysWithEverythingTickedByDefault()
    {
        var cut = RenderWithExportOpen();

        var link = cut.Find("a.matrix-export-download");
        link.GetAttribute("href").ShouldBe(ExcelUrl(WindowStart, WindowStart.AddDays(15)));
        link.HasAttribute("download").ShouldBeTrue();
        cut.Find(".matrix-export-period.is-picked").TextContent.Trim().ShouldBe("Visible days");
        var checks = cut.FindAll(".matrix-export-check input");
        checks.ShouldNotBeEmpty();
        checks.ShouldAllBe(x => x.HasAttribute("checked"));
    }

    [Fact]
    public void FillTheDatesOfAPickedPeriod()
    {
        var cut = RenderWithExportOpen();
        var (from, to) = MatrixExportPeriods.Dates(MatrixExportPeriod.NextMonth, DateOnly.FromDateTime(DateTime.Today))!.Value;

        cut.FindAll(".matrix-export-period").Single(x => x.TextContent.Trim() == "Next month").Click();

        cut.Find("#matrix-export-from").GetAttribute("value").ShouldBe(from.ToString("yyyy-MM-dd"));
        cut.Find("#matrix-export-to").GetAttribute("value").ShouldBe(to.ToString("yyyy-MM-dd"));
        cut.Find("a.matrix-export-download").GetAttribute("href").ShouldBe(ExcelUrl(from, to));
    }

    [Fact]
    public void SwitchToCustomDatesWhenADateIsTyped()
    {
        var cut = RenderWithExportOpen();

        cut.Find("#matrix-export-from").Change("2027-01-01");
        cut.Find("#matrix-export-to").Change("2027-01-31");

        cut.Find(".matrix-export-period.is-picked").TextContent.Trim().ShouldBe("Custom dates");
        cut.Find("a.matrix-export-download").GetAttribute("href")
            .ShouldBe(ExcelUrl(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31)));
    }

    [Fact]
    public void LeaveATemporaryBookingOutOfTheUrlWhenUnticked()
    {
        var cut = RenderWithExportOpen();

        cut.Find("#matrix-export-temporary").Change(false);

        cut.Find("a.matrix-export-download").GetAttribute("href")!.ShouldContain("includeTemporary=false");
    }

    [Fact]
    public void BlockTheDownloadWhenTheEndIsBeforeTheStart()
    {
        var cut = RenderWithExportOpen();

        cut.Find("#matrix-export-from").Change("2027-01-31");
        cut.Find("#matrix-export-to").Change("2027-01-01");

        cut.Find(".matrix-export-download").HasAttribute("href").ShouldBeFalse();
        cut.Find(".matrix-export-error").TextContent.ShouldBe("The end date can't be before the start date.");
    }

    [Fact]
    public void BlockTheDownloadWhenNothingIsTicked()
    {
        var cut = RenderWithExportOpen();

        cut.Find("#matrix-export-grid").Change(false);
        cut.Find("#matrix-export-bookings").Change(false);
        cut.Find("#matrix-export-closures").Change(false);

        cut.Find(".matrix-export-download").HasAttribute("href").ShouldBeFalse();
        cut.Find(".matrix-export-error").TextContent.ShouldBe("Pick at least one thing to export.");
    }

    [Fact]
    public void CloseTheExportOptions()
    {
        var cut = RenderWithExportOpen();

        cut.FindAll(".matrix-export-actions button").Single(x => x.TextContent.Trim() == "Close").Click();

        cut.FindAll(".matrix-export-panel").ShouldBeEmpty();
    }
}
