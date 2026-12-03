using Ardalis.Result;
using Rise.Services.Guests;
using Rise.Shared.Guests;
using Shouldly;

namespace Rise.Services.Tests.Guests;

public class GuestListPdfShould
{
    private static readonly GuestDto.Index[] Guests =
    [
        new() { Id = 1, Name = "Ann Peeters", Email = "ann@example.com", Phone = "+32 470 12 34 56", StayCount = 1, LastCheckIn = new DateOnly(2026, 12, 1), LastCheckOut = new DateOnly(2026, 12, 4), IsStaying = true },
        new() { Id = 2, Name = "Bob Maes", Email = "bob@example.com", Phone = "+39 333 111 2222" },
    ];

    [Theory]
    [InlineData("")]
    [InlineData("ann")]
    public void CreateAPdfFile(string searchTerm)
    {
        var result = GuestListPdf.Create(Guests, searchTerm);

        // every pdf file starts with %PDF
        result.Value.Take(4).ShouldBe("%PDF"u8.ToArray());
    }

    [Theory]
    [InlineData("2026-11-20", "Upcoming stay")]
    [InlineData("2026-12-02", "Current stay")]
    [InlineData("2026-12-04", "Last stay")]
    public void LabelTheStayLikeTheListPage(string today, string label)
    {
        // Ann stays from 1 to 4 December
        Guests[0].StayLabel(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(label);
    }

    [Theory]
    [InlineData("", "There are no guests to print.")]
    [InlineData("nobody", "No guest matches this search, there is nothing to print.")]
    public void RefuseToPrintAnEmptyList(string searchTerm, string reason)
    {
        var result = GuestListPdf.Create([], searchTerm);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldBe([reason]);
    }
}
