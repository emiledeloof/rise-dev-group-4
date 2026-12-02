using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rise.Services.Pricing;
using Rise.Shared.Billing;

namespace Rise.Services.Billing;

/// <summary>turns the final bill into a pdf document, same numbers as the bill page</summary>
public static class BillPdf
{
    // TODO: add the legal details of the estate, address and vat number, ask the client
    internal const string EstateName = "Stazzu La Vigna di Maria";

    // * free for a small company, set here so the tests do not depend on the startup of the server
    static BillPdf() => QuestPDF.Settings.License = LicenseType.Community;

    /// <summary>creates the pdf of the bill, returns the bytes of the file</summary>
    /// <param name="bill">the bill to print</param>
    /// <param name="withVatDetails">
    /// true shows the VAT pct of each line and the VAT per pct,
    /// false shows every price without VAT and no VAT at all,
    /// ignored while VAT is switched off in the settings
    /// </param>
    /// <param name="isDuplicate">true adds the duplicate mark in the header</param>
    public static byte[] Create(BillingDto.Bill bill, bool withVatDetails, bool isDuplicate = false)
    {
        withVatDetails = ShowsVatDetails(bill, withVatDetails);

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(text => text.FontSize(10));

            page.Header().Element(header => ComposeHeader(header, bill, isDuplicate));
            page.Content().PaddingVertical(20).Element(content => ComposeContent(content, bill, withVatDetails));
            page.Footer().AlignCenter().Text(text =>
            {
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }

    /// <summary>creates a copy of a settled bill marked as a duplicate, no new settlement is made</summary>
    public static Result<byte[]> CreateDuplicate(BillingDto.Bill bill)
    {
        // * only a settled bill has an original to copy
        if (!bill.IsSettled)
            return Result.Conflict($"Booking {bill.BookingNumber} is not settled yet, only a settled bill can be printed as a duplicate.");

        // * same default as the pdf endpoint without ?withVat, the vat setting decides
        return Result.Success(Create(bill, bill.IsVatEnabled, isDuplicate: true));
    }

    private static void ComposeHeader(IContainer container, BillingDto.Bill bill, bool isDuplicate)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(EstateName).FontSize(18).SemiBold();
                column.Item().Text("Final bill").FontSize(12);
                if (isDuplicate)
                    column.Item().PaddingTop(6).Text("DUPLICATE").FontSize(14).Bold().FontColor(Colors.Red.Darken2);
            });

            row.RelativeItem().AlignRight().Column(column =>
            {
                column.Item().Text($"Booking {bill.BookingNumber}").SemiBold();
                column.Item().Text($"Guest: {bill.GuestName}");
                column.Item().Text($"Stay: {Date(bill.CheckIn)} to {Date(bill.CheckOut)} ({bill.Nights} nights)");
                // a bill that is not settled yet is only a draft for the guest
                column.Item().Text(bill.SettledAt is { } settledAt
                    ? $"Settled on {Date(DateOnly.FromDateTime(settledAt))}"
                    : "Not settled yet");
            });
        });
    }

    private static void ComposeContent(IContainer container, BillingDto.Bill bill, bool withVatDetails)
    {
        container.Column(column =>
        {
            column.Spacing(15);

            column.Item().Text("Accommodation").SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    if (withVatDetails)
                        columns.RelativeColumn();
                    columns.RelativeColumn();
                });

                HeaderRow(table, withVatDetails, "Room", "Rate", "Nights", "Per night", "Total");
                foreach (var line in bill.Accommodation)
                {
                    Cell(table, $"{line.RoomNumber} {line.RoomName}");
                    Cell(table, line.RateName);
                    Cell(table, line.Nights.ToString(CultureInfo.InvariantCulture), alignRight: true);
                    Cell(table, Euro(Amount(line.PricePerNight, line.VatPercentage, withVatDetails)), alignRight: true);
                    if (withVatDetails)
                        Cell(table, Percent(line.VatPercentage), alignRight: true);
                    Cell(table, Euro(Amount(line.Total, line.VatPercentage, withVatDetails)), alignRight: true);
                }
            });

            ComposeLines(column, "Extra services", bill.ExtraServices, withVatDetails);
            ComposeLines(column, "Other services", bill.OtherServices, withVatDetails);
            ComposePayments(column, bill.Payments);

            column.Item().AlignRight().Width(250).Element(totals => ComposeTotals(totals, bill, withVatDetails));
        });
    }

    // a table of bill lines with a title, left out when there are none
    private static void ComposeLines(ColumnDescriptor column, string title, List<BillingDto.OtherServiceLine> lines, bool withVatDetails)
    {
        if (lines.Count > 0)
        {
            column.Item().Text(title).SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(5);
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    if (withVatDetails)
                        columns.RelativeColumn();
                    columns.RelativeColumn();
                });

                HeaderRow(table, withVatDetails, "Description", "Qty", "Unit price", "Total");
                foreach (var line in lines)
                {
                    Cell(table, line.Description);
                    Cell(table, line.Quantity.ToString(CultureInfo.InvariantCulture), alignRight: true);
                    Cell(table, Euro(Amount(line.UnitPrice, line.VatPercentage, withVatDetails)), alignRight: true);
                    if (withVatDetails)
                        Cell(table, Percent(line.VatPercentage), alignRight: true);
                    Cell(table, Euro(Amount(line.Total, line.VatPercentage, withVatDetails)), alignRight: true);
                }
            });
        }
    }

    private static void ComposePayments(ColumnDescriptor column, List<BillingDto.Payment> payments)
    {
        var paidPayments = payments.Where(p => p.IsPaid).OrderBy(p => p.PaidAt).ToList();
        if (paidPayments.Count > 0)
        {
            column.Item().Text("Payments").SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });

                HeaderRow(table, "Date", "Payment method", "Details", "Amount");
                foreach (var payment in paidPayments)
                {
                    Cell(table, payment.PaidAt is { } paidAt ? Date(DateOnly.FromDateTime(paidAt)) : "-");
                    Cell(table, PaymentMethods.Label(payment.Method));

                    var details = payment.CardLast4 is not null
                        ? $"{payment.CardBrand} •••• {payment.CardLast4}"
                        : (payment.Reference ?? "-");
                    Cell(table, details);

                    Cell(table, Euro(payment.Amount), alignRight: true);
                }
            });
        }
    }

    private static void ComposeTotals(IContainer container, BillingDto.Bill bill, bool withVatDetails)
    {
        container.Column(column =>
        {
            if (withVatDetails)
            {
                TotalLine(column, "Net amount", bill.NetAmount);
                // * one line per vat pct, same groups as the bill page
                foreach (var group in bill.VatGroups.Where(g => g.VatAmount != 0))
                    TotalLine(column, $"VAT {Percent(group.VatPercentage)}", group.VatAmount);
                TotalLine(column, "Total", bill.Total, isBold: true);
            }
            else
            {
                TotalLine(column, "Total (excl. VAT)", bill.NetAmount, isBold: true);
            }

            // ! paid and balance due are the real money, they never leave the VAT out
            TotalLine(column, "Paid", bill.PaidAmount);
            TotalLine(column, "Balance due", bill.OutstandingBalance, isBold: true);
        });
    }

    /// <summary>
    /// whether the pdf shows the VAT details, never while VAT is switched off in the settings
    /// </summary>
    public static bool ShowsVatDetails(BillingDto.Bill bill, bool withVatDetails)
        => withVatDetails && bill.IsVatEnabled;

    /// <summary>the price as on the bill page, or without its VAT when the VAT details are left out</summary>
    private static decimal Amount(decimal grossAmount, decimal vatPercentage, bool withVatDetails)
        => withVatDetails ? grossAmount : PriceCalculator.ExclusiveOfVat(grossAmount, vatPercentage);

    /// <summary>the titles of a table, the VAT column goes just before the last one (the total)</summary>
    private static void HeaderRow(TableDescriptor table, bool withVatDetails, params string[] titles)
    {
        string[] columns = withVatDetails ? [.. titles[..^1], "VAT", titles[^1]] : titles;
        HeaderRow(table, columns);
    }

    private static void HeaderRow(TableDescriptor table, params string[] titles)
    {
        foreach (var title in titles)
            table.Cell().BorderBottom(1).PaddingBottom(4).Text(title).SemiBold();
    }

    private static void Cell(TableDescriptor table, string text, bool alignRight = false)
    {
        var cell = table.Cell().PaddingVertical(3);
        (alignRight ? cell.AlignRight() : cell).Text(text);
    }

    private static void TotalLine(ColumnDescriptor column, string label, decimal amount, bool isBold = false)
    {
        column.Item().Row(row =>
        {
            var labelText = row.RelativeItem().Text(label);
            var amountText = row.AutoItem().Text(Euro(amount));
            if (isBold)
            {
                labelText.SemiBold();
                amountText.SemiBold();
            }
        });
    }

    // same format as the site, eg €1,250.00
    private static string Euro(decimal amount) => "€" + amount.ToString("N2", CultureInfo.InvariantCulture);

    private static string Percent(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture) + " %";

    private static string Date(DateOnly date) => date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
}
