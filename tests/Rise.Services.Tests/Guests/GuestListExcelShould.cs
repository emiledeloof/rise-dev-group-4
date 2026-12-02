using Ardalis.Result;
using ClosedXML.Excel;
using Rise.Services.Guests;
using Rise.Shared.Guests;
using Shouldly;

namespace Rise.Services.Tests.Guests;

/// <summary>
/// builds a real file and opens it again, so the tests check what the admin sees in excel
/// </summary>
public class GuestListExcelShould
{
    private static readonly GuestDto.Index[] Guests =
    [
        new() { Id = 1, Name = "Ann Peeters", Email = "ann@example.com", Phone = "+32 470 12 34 56", StayCount = 1, LastCheckIn = new DateOnly(2026, 12, 1), LastCheckOut = new DateOnly(2026, 12, 4), IsStaying = true },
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
        sheet.Cell(2, 5).GetString().ShouldBe("Yes");
        sheet.Cell(2, 6).GetDateTime().ShouldBe(new DateTime(2026, 12, 1));
        sheet.Cell(2, 7).GetDateTime().ShouldBe(new DateTime(2026, 12, 4));
        sheet.LastRowUsed()!.RowNumber().ShouldBe(3);
    }

    [Fact]
    public void LeaveTheDatesEmptyForAGuestWithoutStay()
    {
        var sheet = Open(GuestListExcel.Create(Guests, "").Value);

        sheet.Cell(3, 5).GetString().ShouldBe("No");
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
