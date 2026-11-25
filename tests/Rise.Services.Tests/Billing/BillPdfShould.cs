using Ardalis.Result;
using Rise.Services.Billing;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Services.Tests.Billing;

public class BillPdfShould
{
    private static BillingDto.Bill Bill() => new()
    {
        BookingId = 7,
        BookingNumber = "20261004-SVM-000007",
        Status = BookingStatus.Settled,
        GuestName = "Jan Janssens",
        CheckIn = new DateOnly(2026, 10, 10),
        CheckOut = new DateOnly(2026, 10, 12),
        Nights = 2,
        Accommodation =
        [
            new() { RoomNumber = "101", RoomName = "Standard Room", RateName = "Flexible", Nights = 2, PricePerNight = 100m, VatPercentage = 10m, Total = 200m },
        ],
        OtherServices =
        [
            new() { Id = 1, Description = "Minibar", Quantity = 1, UnitPrice = 8m, VatPercentage = 22m, Total = 8m },
        ],
        AccommodationTotal = 200m,
        OtherServicesTotal = 8m,
        VatGroups = [],
        NetAmount = 188.36m,
        VatAmount = 19.64m,
        Total = 208m,
        Payments = [],
        PaidAmount = 50m,
        RefundedAmount = 0m,
        CancellationFeesTotal = 0m,
        OutstandingBalance = 158m,
        SettledAt = new DateTime(2026, 10, 12, 10, 0, 0, DateTimeKind.Utc),
        IsVatEnabled = true,
    };

    [Fact]
    public void CreateAPdfFile()
    {
        var bytes = BillPdf.Create(Bill(), withVatDetails: true);

        // every pdf file starts with %PDF
        bytes.Take(4).ShouldBe("%PDF"u8.ToArray());
    }

    [Fact]
    public void CreateAPdfForAnOpenBillWithoutOtherServices()
    {
        var bill = Bill();
        bill.SettledAt = null;
        bill.OtherServices = [];

        BillPdf.Create(bill, withVatDetails: true).Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void CreateAPdfWithoutVatDetails()
    {
        var bytes = BillPdf.Create(Bill(), withVatDetails: false);

        bytes.Take(4).ShouldBe("%PDF"u8.ToArray());
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void ShowVatDetailsOnlyWhenVatIsEnabled(bool isVatEnabled, bool withVatDetails, bool expected)
    {
        var bill = Bill();
        bill.IsVatEnabled = isVatEnabled;

        BillPdf.ShowsVatDetails(bill, withVatDetails).ShouldBe(expected);
    }

    [Fact]
    public void CreateAPdfWhenVatDetailsAreAskedButVatIsOff()
    {
        var bill = Bill();
        bill.IsVatEnabled = false;

        var bytes = BillPdf.Create(bill, withVatDetails: true);

        bytes.Take(4).ShouldBe("%PDF"u8.ToArray());
    }

    [Fact]
    public void CreateADuplicateOfASettledBill()
    {
        var result = BillPdf.CreateDuplicate(Bill());

        result.IsSuccess.ShouldBeTrue();
        result.Value.Take(4).ShouldBe("%PDF"u8.ToArray());
    }

    [Fact]
    public void RefuseADuplicateOfABillThatIsNotSettled()
    {
        var bill = Bill();
        bill.SettledAt = null;

        var result = BillPdf.CreateDuplicate(bill);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldHaveSingleItem().ShouldContain("only a settled bill can be printed as a duplicate");
    }

    [Fact]
    public void CreateAPdfWithMultiplePayments()
    {
        var bill = Bill();
        bill.Payments =
        [
            new()
            {
                Id = 1,
                Amount = 100m,
                Method = PaymentMethods.Online,
                PaidAt = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc),
                CardBrand = "visa",
                CardLast4 = "4242",
            },
            new()
            {
                Id = 2,
                Amount = 58m,
                Method = PaymentMethods.Online,
                PaidAt = new DateTime(2026, 10, 11, 10, 0, 0, DateTimeKind.Utc),
                CardBrand = "mastercard",
                CardLast4 = "5555",
            },
            new()
            {
                Id = 3,
                Amount = 50m,
                Method = PaymentMethods.Online,
                PaidAt = null, // open, should not be in the paid payments table
            }
        ];
        bill.PaidAmount = 158m;
        bill.OutstandingBalance = 50m;

        var bytes = BillPdf.Create(bill, withVatDetails: true);

        bytes.Take(4).ShouldBe("%PDF"u8.ToArray());
        bytes.Length.ShouldBeGreaterThan(1000);
    }
}
