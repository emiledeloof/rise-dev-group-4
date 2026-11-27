using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for <see cref="BookingRequest.MatrixExport.Validator"/>, the same rules run on the client and on the server
/// </summary>
public class MatrixExportValidatorShould
{
    private readonly BookingRequest.MatrixExport.Validator _validator = new();

    private static readonly DateOnly From = new(2026, 12, 1);

    [Fact]
    public void AcceptAMonth()
    {
        _validator.Validate(new BookingRequest.MatrixExport { From = From, To = From.AddMonths(1) }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AcceptASingleDay()
    {
        _validator.Validate(new BookingRequest.MatrixExport { From = From, To = From }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAnEndBeforeTheStart()
    {
        var result = _validator.Validate(new BookingRequest.MatrixExport { From = From, To = From.AddDays(-1) });

        result.IsValid.ShouldBeFalse();
        // only the order is wrong, the length rule stays quiet
        result.Errors.Count.ShouldBe(1);
    }

    [Fact]
    public void AcceptTheLongestPeriod()
    {
        var request = new BookingRequest.MatrixExport { From = From, To = From.AddDays(BookingRequest.MatrixExport.MaxDays - 1) };

        request.Days.ShouldBe(BookingRequest.MatrixExport.MaxDays);
        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAPeriodLongerThanAYear()
    {
        var request = new BookingRequest.MatrixExport { From = From, To = From.AddDays(BookingRequest.MatrixExport.MaxDays) };

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectMissingDates()
    {
        _validator.Validate(new BookingRequest.MatrixExport()).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectAnExportWithoutAnySheet()
    {
        var request = new BookingRequest.MatrixExport
        {
            From = From,
            To = From,
            IncludeGrid = false,
            IncludeBookings = false,
            IncludeClosures = false,
        };

        _validator.Validate(request).Errors.Single().ErrorMessage.ShouldBe("Pick at least one thing to export.");
    }

    [Fact]
    public void RejectBookingsWithoutAnyStatus()
    {
        var request = new BookingRequest.MatrixExport
        {
            From = From,
            To = From,
            IncludeOccupied = false,
            IncludeTemporary = false,
            IncludeSettled = false,
        };

        _validator.Validate(request).Errors.Single().ErrorMessage.ShouldBe("Pick at least one booking status.");
    }

    [Fact]
    public void AcceptOnlyTheClosuresWithoutAnyStatus()
    {
        // the closures sheet has no booking in it
        var request = new BookingRequest.MatrixExport
        {
            From = From,
            To = From,
            IncludeGrid = false,
            IncludeBookings = false,
            IncludeOccupied = false,
            IncludeTemporary = false,
            IncludeSettled = false,
        };

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void BuildTheQueryStringOfTheExportUrl()
    {
        var request = new BookingRequest.MatrixExport { From = From, To = From.AddDays(30), IncludeTemporary = false };

        request.ToString().ShouldBe(
            "?from=2026-12-01&to=2026-12-31&includeGrid=true&includeBookings=true&includeClosures=true"
            + "&includeOccupied=true&includeTemporary=false&includeSettled=true");
    }
}
