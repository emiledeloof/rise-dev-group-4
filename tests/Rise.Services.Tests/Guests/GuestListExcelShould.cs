using Ardalis.Result;
using ClosedXML.Excel;
using Rise.Services.Guests;
using Rise.Shared.Common;
using Rise.Shared.Guests;
using Shouldly;

namespace Rise.Services.Tests.Guests;

/// <summary>
/// builds a real file and opens it again, so the tests check what the admin sees in excel
/// </summary>
public class GuestListExcelShould
{
    // the export labels the stay on the real day, so the stays are set around it
    private static readonly DateOnly Today = EstateClock.Today();

    private static readonly GuestDto.Index[] Guests =
    [
        new() { Id = 1, Name = "Ann Peeters", Email = "ann@example.com", Phone = "+32 470 12 34 56", StayCount = 1, LastCheckIn = Today.AddDays(-1), LastCheckOut = Today.AddDays(2), IsStaying = true },
        new() { Id = 2, Name = "Bob Maes", Email = "bob@example.com", Phone = "+39 333 111 2222" },
    ];

    private static IXLWorksheet Open(byte[] file) => new XLWorkbook(new MemoryStream(file)).Worksheet(GuestListExcel.Sheet);

    [Fact]
    public void WriteOneLinePerGuestWithTheContactDetails()
    {
        var sheet = Open(GuestListExcel.Create(Guests, "").Value);

        sheet.Cell(1, 1).GetString().ShouldBe("Name");
        sheet.Cell(2, 1).GetString().ShouldBe("Ann Peeters");
        sheet.Cell(2, 2).GetString().ShouldBe("ann@example.com");
        sheet.Cell(2, 3).GetString().ShouldBe("+32 470 12 34 56");
        sheet.Cell(2, 4).GetValue<int>().ShouldBe(1);
        sheet.Cell(2, 5).GetString().ShouldBe("Current stay");
        sheet.Cell(2, 6).GetDateTime().ShouldBe(Today.AddDays(-1).ToDateTime(TimeOnly.MinValue));
        sheet.Cell(2, 7).GetDateTime().ShouldBe(Today.AddDays(2).ToDateTime(TimeOnly.MinValue));
        sheet.LastRowUsed()!.RowNumber().ShouldBe(3);
    }

    [Fact]
    public void LeaveTheStayEmptyForAGuestWithoutStay()
    {
        var sheet = Open(GuestListExcel.Create(Guests, "").Value);

        sheet.Cell(3, 5).IsEmpty().ShouldBeTrue();
        sheet.Cell(3, 6).IsEmpty().ShouldBeTrue();
        sheet.Cell(3, 7).IsEmpty().ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "There are no guests to export.")]
    [InlineData("nobody", "No guest matches this search, there is nothing to export.")]
    public void RefuseToExportAnEmptyList(string searchTerm, string reason)
    {
        var result = GuestListExcel.Create([], searchTerm);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldBe([reason]);
    }
}
