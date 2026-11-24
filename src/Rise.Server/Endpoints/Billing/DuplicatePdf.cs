using Rise.Services.Billing;
using Rise.Shared.Billing;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Billing;

/// <summary>returns a copy of a settled bill marked as a duplicate, opened in the browser to print it</summary>
public sealed class DuplicatePdf(IBillingService billingService) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/api/bookings/{bookingId}/bill/pdf/duplicate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var bill = await billingService.GetBillAsync(Route<int>("bookingId"), ct);
        if (!bill.IsSuccess)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        var pdf = BillPdf.CreateDuplicate(bill.Value);
        if (!pdf.IsSuccess)
        {
            // the link opens in a new tab, so the reason is sent as plain text the admin can read
            await Send.StringAsync(pdf.Errors.First(), StatusCodes.Status409Conflict, cancellation: ct);
            return;
        }

        // no file name, so the browser shows the pdf instead of downloading it
        await Send.BytesAsync(pdf.Value, contentType: "application/pdf", cancellation: ct);
    }
}
