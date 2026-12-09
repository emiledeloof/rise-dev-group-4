namespace Rise.Shared.Billing;

/// <summary>
/// The final bill of a booking for the admin: what the guest used, what is paid and what is still open.
/// Every call returns the whole bill, so the page can show the new totals right after a change.
/// </summary>
public interface IBillingService
{
    Task<Result<BillingDto.Bill>> GetBillAsync(int bookingId, CancellationToken ctx = default);

    /// <summary>
    /// Adds a free line, eg minibar, the bill of a cancelled booking can't be changed.
    /// </summary>
    Task<Result<BillingDto.Bill>> AddLineAsync(BillingRequest.AddLine request, CancellationToken ctx = default);

    /// <summary>
    /// Adds an extra service of the catalogue, it must be active, fit the stay and not be on the bill yet.
    /// </summary>
    Task<Result<BillingDto.Bill>> AddExtraServiceAsync(BillingRequest.AddExtraService request, CancellationToken ctx = default);

    Task<Result<BillingDto.Bill>> EditLineAsync(BillingRequest.EditLine request, CancellationToken ctx = default);

    Task<Result<BillingDto.Bill>> DeleteLineAsync(BillingRequest.DeleteLine request, CancellationToken ctx = default);

    /// <summary>
    /// Records a payment taken on site, at most the outstanding balance, not on a cancelled or settled booking.
    /// </summary>
    Task<Result<BillingDto.Bill>> RecordPaymentAsync(BillingRequest.RecordPayment request, CancellationToken ctx = default);

    /// <summary>
    /// Soft deletes an on-site payment recorded by mistake, Stripe payments stay.
    /// </summary>
    Task<Result<BillingDto.Bill>> DeletePaymentAsync(BillingRequest.DeletePayment request, CancellationToken ctx = default);

    /// <summary>closes the bill without recording a payment, a bill is settled only once and can't be changed afterwards</summary>
    Task<Result<BillingDto.Bill>> SettleAsync(BillingRequest.Settle request, CancellationToken ctx = default);

    /// <summary>reopens a settled bill so a mistake can be corrected, only a settled bill can be reopened</summary>
    Task<Result<BillingDto.Bill>> UndoSettlementAsync(BillingRequest.UndoSettlement request, CancellationToken ctx = default);

    /// <summary>
    /// Creates a Stripe payment link for an additional amount on a booking, eg for an added service.
    /// </summary>
    Task<Result<BillingDto.PaymentLinkResult>> CreatePaymentLinkAsync(BillingRequest.CreatePaymentLink request, CancellationToken ctx = default);

    /// <summary>
    /// E-mails the link of an open Stripe payment to the guest, the link is then valid for 15 minutes.
    /// When nothing is paid on the booking yet, its rooms are given back once the link runs out.
    /// </summary>
    Task<Result<BillingDto.Bill>> SendPaymentLinkAsync(BillingRequest.SendPaymentLink request, CancellationToken ctx = default);
}
