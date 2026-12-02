using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Rise.Shared.Bookings;

namespace Rise.Client.Pages;

public partial class BookingMatrix
{
    private const int WindowDays = 16;

    // Start yesterday so today is always visible in the grid
    private DateOnly _windowStart = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);

    // the options of the excel export, null while its popup is closed
    private BookingRequest.MatrixExport? _export;
    private MatrixExportPeriod _exportPeriod = MatrixExportPeriod.VisibleWindow;
    private static readonly BookingRequest.MatrixExport.Validator ExportValidator = new();

    private BookingResponse.Matrix? _matrix;
    private string? _errorMessage;

    private int? _popupBookingId;
    private double _popupX;
    private double _popupY;

    [Inject] public required IBookingAdminService BookingAdminService { get; set; }

    private IEnumerable<DateOnly> Days =>
        Enumerable.Range(0, WindowDays).Select(i => _windowStart.AddDays(i));

    private string WindowLabel =>
        $"{_windowStart:d MMM} – {_windowStart.AddDays(WindowDays - 1):d MMM yyyy}";

    protected override async Task OnInitializedAsync()
        => await LoadAsync();

    /// <summary>
    /// the first error of the export period, null when the file can be downloaded,
    /// same validator as the server so both refuse the same periods
    /// </summary>
    private string? ExportError => _export is null
        ? null
        : ExportValidator.Validate(_export).Errors.FirstOrDefault()?.ErrorMessage;

    // ToString of the request builds the query string
    private string ExcelUrl => $"/api/bookings/matrix/excel{_export}";

    private async Task LoadAsync()
    {
        _matrix = null;
        _errorMessage = null;

        var result = await BookingAdminService.GetMatrixAsync(new BookingRequest.Matrix
        {
            WindowStart = _windowStart,
            WindowDays = WindowDays,
        });

        if (!result.IsSuccess)
        {
            _errorMessage = "Could not load the booking matrix.";
            return;
        }

        _matrix = result.Value;
    }

    private async Task PreviousWindowAsync()
    {
        _windowStart = _windowStart.AddDays(-WindowDays);
        await LoadAsync();
    }

    private async Task NextWindowAsync()
    {
        _windowStart = _windowStart.AddDays(WindowDays);
        await LoadAsync();
    }

    // the picked day comes 2nd like today on the first load, so the day before stays visible
    private async Task JumpToAsync(ChangeEventArgs e)
    {
        if (!DateOnly.TryParseExact(e.Value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return;

        _windowStart = day.AddDays(-1);
        await LoadAsync();
    }

    private async Task TodayAsync()
    {
        _windowStart = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
        await LoadAsync();
    }

    // opens on the visible days with everything ticked, the admin narrows it down from there
    private void OpenExport()
    {
        _export = new BookingRequest.MatrixExport();
        PickPeriod(MatrixExportPeriod.VisibleWindow);
    }

    private void CloseExport() => _export = null;

    private void PickPeriod(MatrixExportPeriod period)
    {
        if (_export is null)
            return;

        _exportPeriod = period;
        var dates = period == MatrixExportPeriod.VisibleWindow
            ? (_windowStart, _windowStart.AddDays(WindowDays - 1))
            : MatrixExportPeriods.Dates(period, DateOnly.FromDateTime(DateTime.Today));

        // custom dates keep the dates already in the fields
        if (dates is var (from, to))
        {
            _export.From = from;
            _export.To = to;
        }
    }

    private void SetExportFrom(ChangeEventArgs e)
    {
        if (_export is not null && TryReadDate(e, out var day))
        {
            _export.From = day;
            _exportPeriod = MatrixExportPeriod.Custom;
        }
    }

    private void SetExportTo(ChangeEventArgs e)
    {
        if (_export is not null && TryReadDate(e, out var day))
        {
            _export.To = day;
            _exportPeriod = MatrixExportPeriod.Custom;
        }
    }

    // an emptied date field keeps the last date
    private static bool TryReadDate(ChangeEventArgs e, out DateOnly day)
        => DateOnly.TryParseExact(e.Value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static bool IsToday(DateOnly day)
        => day == DateOnly.FromDateTime(DateTime.Today);

    private void ShowPopup(int bookingId, double x, double y)
    {
        _popupBookingId = bookingId;
        _popupX = x + 14;
        _popupY = y - 10;
    }

    private void HidePopup()
    {
        _popupBookingId = null;
    }

    public record MatrixCellItem(
        int ColSpan,
        CellStatus Status,
        BookingDto.MatrixBooking? Booking,
        BookingDto.MatrixClosure? Closure = null
    );

    private List<MatrixCellItem> GetRowCells(BookingDto.MatrixRow row)
    {
        var items = new List<MatrixCellItem>();
        var dayIndex = 0;

        while (dayIndex < WindowDays)
        {
            var day = _windowStart.AddDays(dayIndex);

            // Prefer Settled and Occupied over Temporary when both somehow cover the same day
            var booking =
                row.Bookings.FirstOrDefault(b => b.Status is CellStatus.Settled or CellStatus.Occupied && b.CheckIn <= day && b.CheckOut > day)
                ?? row.Bookings.FirstOrDefault(b => b.Status == CellStatus.Temporary && b.CheckIn <= day && b.CheckOut > day);

            if (booking is not null)
            {
                // Span until the booking's checkout (clamped to the window)
                var bookingStart = dayIndex;
                while (dayIndex < WindowDays)
                {
                    var nextDay = _windowStart.AddDays(dayIndex);
                    if (nextDay >= booking.CheckOut)
                        break;
                    dayIndex++;
                }
                items.Add(new MatrixCellItem(dayIndex - bookingStart, booking.Status, booking));
            }
            else
            {
                var closure = row.Closures
                    .FirstOrDefault(d => d.From <= day && d.To >= day);

                if (closure is not null)
                {
                    // Span until closure end (clamped to the window)
                    var closureStart = dayIndex;
                    while (dayIndex < WindowDays)
                    {
                        var nextDay = _windowStart.AddDays(dayIndex);
                        if (nextDay > closure.To)
                            break;
                        dayIndex++;
                    }
                    items.Add(new MatrixCellItem(dayIndex - closureStart, CellStatus.Closed, null, closure));
                }
                else
                {
                    // Accumulate consecutive available days (stopping at the next booking or closure)
                    var freeStart = dayIndex;
                    while (dayIndex < WindowDays)
                    {
                        var nextDay = _windowStart.AddDays(dayIndex);
                        var hitsBooking = row.Bookings.Any(b =>
                            b.Status != CellStatus.Available
                            && b.CheckIn <= nextDay && b.CheckOut > nextDay);
                        var hitsClosure = row.Closures.Any(d =>
                            d.From <= nextDay && d.To >= nextDay);

                        if (hitsBooking || hitsClosure)
                            break;
                        dayIndex++;
                    }
                    items.Add(new MatrixCellItem(dayIndex - freeStart, CellStatus.Available, null));
                }
            }
        }

        return items;
    }
}

