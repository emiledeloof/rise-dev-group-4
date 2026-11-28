using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rise.Client.Common;
using Rise.Shared.Billing;
using Rise.Client.VatRates;
using Rise.Shared.ExtraServices;
using Rise.Shared.VatRates;

namespace Rise.Client.Billing;

/// <summary>
/// admin final bill of a booking, what the guest used, what is paid and what is still open
/// the admin can add, change and delete free lines like minibar here, and add extra services of the catalogue like breakfast
/// </summary>
public partial class Bill
{
    /// <summary>
    /// id of the booking from the url, eg /admin/bookings/3/bill
    /// </summary>
    [Parameter] public int BookingId { get; set; }

    /// <summary>where the admin came from, "invoices" when opened from the invoice list</summary>
    [SupplyParameterFromQuery(Name = "from")] public string? From { get; set; }

    private bool CameFromInvoices => From == "invoices";

    private string BackUrl => CameFromInvoices ? "admin/invoice-list" : $"admin/bookings/{BookingId}";

    private string BackLabel => CameFromInvoices ? "Invoices" : "Booking";

    [Inject] public required IBillingService BillingService { get; set; }

    [Inject] public required IExtraServiceService ExtraServiceService { get; set; }

    [Inject] public required IVatRateService VatRateService { get; set; }

    // the managed VAT rates for the line sheet, loaded the 1st time the sheet opens
    private IReadOnlyList<VatRateDto.Index>? _vatRates;

    [Inject] public IJSRuntime? JSRuntime { get; set; }

    // bill from the api, null while loading or when it could not be loaded
    private BillingDto.Bill? _bill;

    private bool _isLoading = true;

    // msg shown when there is no bill to show
    private string? _errorMessage;

    // form of the line sheet, the sheet is open while it is set, LineId 0 means a new line
    private BillingRequest.EditLine? _lineForm;

    private bool _isSaving;

    // why the server refused the line, shown in the sheet
    private string? _lineError;

    // line that asks "delete this line?", only 1 at a time
    private int? _confirmDeleteId;

    private bool _isDeleting;

    // why the server refused the delete, shown under the line
    private string? _deleteError;

    // form of the extra service sheet, the sheet is open while it is set
    private BillingRequest.AddExtraService? _extraForm;

    // the active extra services of the catalogue, loaded the 1st time the sheet opens, null while loading or when it failed
    private List<ExtraServiceDto.Index>? _catalogue;

    private bool _isSavingExtra;

    // why the catalogue could not be loaded or the server refused the extra, shown in the sheet
    private string? _extraError;

    private ExtraServiceDto.Index? SelectedExtra => _catalogue?.FirstOrDefault(x => x.Id == _extraForm?.ExtraServiceId);

    // same rule as the server and the booking flow, eg breakfast at most once per night
    private int MaxQuantity => SelectedExtra is { } extra
        ? ExtraServicePricing.MaxQuantity(extra.Cadence, extra.IsPerPerson, _bill!.Nights, _bill.Adults)
        : 1;

    private string QuantityLabel => SelectedExtra switch
    {
        { Cadence: ChargeCadence.PerNight } => "Nights",
        { IsPerPerson: true } => "Guests",
        _ => "Quantity",
    };

    // form of the payment sheet, the sheet is open while it is set
    private BillingRequest.RecordPayment? _paymentForm;

    private bool _isRecording;

    // why the server refused the payment, shown in the sheet
    private string? _paymentError;

    // form of the payment link sheet, open while set
    private BillingRequest.CreatePaymentLink? _paymentLinkForm;

    private bool _isCreatingPaymentLink;

    private string? _paymentLinkError;

    private string? _createdPaymentLinkUrl;

    private bool _copiedLink;

    private int? _copiedPaymentId;

    // on-site payment that asks "delete this payment?", only 1 at a time
    private int? _confirmDeletePaymentId;

    private bool _isDeletingPayment;

    private string? _deletePaymentError;

    // the settle button asks for a confirmation first, money is recorded
    private bool _confirmSettle;

    private bool _isSettling;

    // why the server refused the settlement, shown under the buttons
    private string? _settleError;

    // undoing a settlement asks for a confirmation first, the bill can be changed again afterwards
    private bool _confirmUndoSettlement;

    private bool _isUndoingSettlement;

    // why the server refused to undo the settlement, shown under the buttons
    private string? _undoSettlementError;

    /// <summary>print the bill with its VAT details, the VAT setting is the default</summary>
    private bool _withVatDetails;

    // the server leaves the VAT details out anyway while VAT is off in the settings
    private string PdfUrl => $"/api/bookings/{BookingId}/bill/pdf?withVat={(_withVatDetails && _bill!.IsVatEnabled ? "true" : "false")}";

    private bool IsNewLine => _lineForm is { LineId: 0 };

    // a payment only makes sense while something is still open and the bill isn't closed yet
    private bool CanRecordPayment => _bill is { IsClosed: false, OutstandingBalance: > 0 };

    private bool CanCreatePaymentLink => _bill is { IsClosed: false, OutstandingBalance: > 0 };

    // a settled bill is closed, its payments stay as they are
    private bool CanDeletePayments => _bill is { IsClosed: false };

    private decimal BalanceAfterPayment => _bill!.OutstandingBalance - (_paymentForm?.Amount ?? 0m);

    private List<BillingDto.AccommodationLine> CancelledRooms => _bill!.Accommodation.Where(x => x.IsCancelled).ToList();

    // rooms can be cancelled on different days, the booking is only fully cancelled from the last one on
    private DateTime LastCancelledAt => CancelledRooms.Max(x => x.Cancellation!.CancelledAt);

    /// <summary>
    /// runs when the page opens and each time the id in the url changes, loads the bill
    /// </summary>
    protected override async Task OnParametersSetAsync()
    {
        _isLoading = true;
        _bill = null;
        _errorMessage = null;
        _lineForm = null;
        _confirmDeleteId = null;
        _extraForm = null;
        _paymentForm = null;
        _confirmDeletePaymentId = null;
        _confirmSettle = false;
        _settleError = null;
        _confirmUndoSettlement = false;
        _undoSettlementError = null;

        var result = await BillingService.GetBillAsync(BookingId);

        if (result.IsSuccess)
        {
            _bill = result.Value;
            // only set when the bill opens, changing a line keeps what the admin picked
            _withVatDetails = _bill.IsVatEnabled;
        }
        else if (result.Status == ResultStatus.NotFound)
            _errorMessage = "This booking could not be found.";
        else
            _errorMessage = "Sorry, we could not load this bill. Please try again later.";

        _isLoading = false;
    }

    private async Task<IReadOnlyList<VatRateDto.Index>> LoadVatRatesAsync()
    {
        if (_vatRates is not null)
            return _vatRates;

        var result = await VatRateService.GetIndexAsync();
        if (!result.IsSuccess)
        {
            _lineError = "The VAT rates could not be loaded.";
            return [];
        }

        _vatRates = result.Value.VatRates;
        return _vatRates;
    }

    private async Task OpenAddLine()
    {
        _lineError = null;
        _confirmDeleteId = null;
        var rates = await LoadVatRatesAsync();
        _lineForm = new BillingRequest.EditLine { BookingId = BookingId, VatPercentage = VatRateOptions.Default(rates) };
    }

    private async Task OpenEditLine(BillingDto.OtherServiceLine line)
    {
        _lineError = null;
        _confirmDeleteId = null;
        var rates = await LoadVatRatesAsync();
        _lineForm = new BillingRequest.EditLine
        {
            BookingId = BookingId,
            LineId = line.Id,
            Description = line.Description,
            Quantity = line.Quantity,
            UnitPrice = line.UnitPrice,
            // a rate removed since stays on the line, the sheet shows it as an extra option
            VatPercentage = VatRateOptions.Match(rates, line.VatPercentage),
        };
    }

    private void CloseLineSheet()
    {
        if (!_isSaving)
            _lineForm = null;
    }

    private async Task SaveLineAsync()
    {
        _isSaving = true;
        _lineError = null;

        // a new line is sent as AddLine, so the json has no LineId
        var result = IsNewLine
            ? await BillingService.AddLineAsync(_lineForm!)
            : await BillingService.EditLineAsync(_lineForm!);

        _isSaving = false;

        if (!result.IsSuccess)
        {
            _lineError = ErrorOf(result, "Sorry, the line could not be saved. Please try again later.");
            return;
        }

        _bill = result.Value;
        _lineForm = null;
    }

    private async Task OpenAddExtraAsync()
    {
        _extraError = null;
        _confirmDeleteId = null;
        _extraForm = new BillingRequest.AddExtraService { BookingId = BookingId };

        if (_catalogue is not null)
            return;

        var result = await ExtraServiceService.GetIndexAsync(onlyActive: true);
        if (result.IsSuccess)
            _catalogue = result.Value.Services.OrderBy(x => x.Name).ToList();
        else
            _extraError = "Sorry, the extra services could not be loaded. Please try again later.";
    }

    private void CloseExtraSheet()
    {
        if (!_isSavingExtra)
            _extraForm = null;
    }

    // a new pick can have a lower max, eg a per stay extra after breakfast for 3 nights
    private void ClampQuantity() => _extraForm!.Quantity = Math.Clamp(_extraForm.Quantity, 1, MaxQuantity);

    private async Task SaveExtraAsync()
    {
        _isSavingExtra = true;
        _extraError = null;

        var result = await BillingService.AddExtraServiceAsync(_extraForm!);

        _isSavingExtra = false;

        if (!result.IsSuccess)
        {
            _extraError = ErrorOf(result, "Sorry, the extra service could not be added. Please try again later.");
            return;
        }

        _bill = result.Value;
        _extraForm = null;
    }

    private static string CadenceText(ExtraServiceDto.Index extra) => (extra.Cadence, extra.IsPerPerson) switch
    {
        (ChargeCadence.PerNight, true) => "per person per night",
        (ChargeCadence.PerNight, false) => "per night",
        (_, true) => "per person",
        _ => "per stay",
    };

    private void AskDelete(int lineId)
    {
        _deleteError = null;
        _confirmDeleteId = lineId;
    }

    private void KeepLine()
    {
        if (!_isDeleting)
            _confirmDeleteId = null;
    }

    private async Task DeleteLineAsync(int lineId)
    {
        _isDeleting = true;
        _deleteError = null;

        var result = await BillingService.DeleteLineAsync(new BillingRequest.DeleteLine { BookingId = BookingId, LineId = lineId });

        _isDeleting = false;

        if (!result.IsSuccess)
        {
            _deleteError = ErrorOf(result, "Sorry, the line could not be deleted. Please try again later.");
            return;
        }

        _bill = result.Value;
        _confirmDeleteId = null;
    }

    /// <summary>
    /// opens the payment sheet with the whole open balance, the most common case at checkout
    /// </summary>
    private void OpenRecordPayment()
    {
        _paymentError = null;
        _confirmDeletePaymentId = null;
        _paymentForm = new BillingRequest.RecordPayment
        {
            BookingId = BookingId,
            Amount = _bill!.OutstandingBalance,
        };
    }

    private void ClosePaymentSheet()
    {
        if (!_isRecording)
            _paymentForm = null;
    }

    private async Task RecordPaymentAsync()
    {
        _isRecording = true;
        _paymentError = null;

        var result = await BillingService.RecordPaymentAsync(_paymentForm!);

        _isRecording = false;

        if (!result.IsSuccess)
        {
            _paymentError = ErrorOf(result, "Sorry, the payment could not be recorded. Please try again later.");
            return;
        }

        _bill = result.Value;
        _paymentForm = null;
    }

    private void OpenPaymentLink()
    {
        _paymentLinkError = null;
        _createdPaymentLinkUrl = null;
        _copiedLink = false;
        _paymentLinkForm = new BillingRequest.CreatePaymentLink
        {
            BookingId = BookingId,
            Amount = _bill!.OutstandingBalance > 0 ? _bill.OutstandingBalance : 0.01m,
        };
    }

    private void ClosePaymentLinkSheet()
    {
        if (!_isCreatingPaymentLink)
        {
            _paymentLinkForm = null;
            _paymentLinkError = null;
            _createdPaymentLinkUrl = null;
            _copiedLink = false;
        }
    }

    private async Task CreatePaymentLinkAsync()
    {
        if (_paymentLinkForm is null)
            return;

        _isCreatingPaymentLink = true;
        _paymentLinkError = null;
        _createdPaymentLinkUrl = null;
        _copiedLink = false;

        var result = await BillingService.CreatePaymentLinkAsync(_paymentLinkForm);

        _isCreatingPaymentLink = false;

        if (!result.IsSuccess)
        {
            _paymentLinkError = result.ValidationErrors.Select(x => x.ErrorMessage)
                .Concat(result.Errors)
                .FirstOrDefault() ?? "Sorry, the payment link could not be created. Please try again later.";
            return;
        }

        _createdPaymentLinkUrl = result.Value.PaymentLinkUrl;
        _bill = result.Value.Bill;
    }

    private async Task CopyToClipboardAsync(string? url, int? paymentId = null)
    {
        if (JSRuntime is null || string.IsNullOrWhiteSpace(url))
            return;

        try
        {
            await JSRuntime.InvokeVoidAsync("navigator.clipboard.writeText", url);
            if (paymentId is { } id)
            {
                _copiedPaymentId = id;
                StateHasChanged();
                await Task.Delay(2000);
                if (_copiedPaymentId == id)
                {
                    _copiedPaymentId = null;
                }
            }
            else
            {
                _copiedLink = true;
            }
        }
        catch
        {
            // fallback if clipboard API not available
        }
    }

    private void AskDeletePayment(int paymentId)
    {
        _deletePaymentError = null;
        _confirmDeletePaymentId = paymentId;
    }

    private void KeepPayment()
    {
        if (!_isDeletingPayment)
            _confirmDeletePaymentId = null;
    }

    private async Task DeletePaymentAsync(int paymentId)
    {
        _isDeletingPayment = true;
        _deletePaymentError = null;

        var result = await BillingService.DeletePaymentAsync(new BillingRequest.DeletePayment { BookingId = BookingId, PaymentId = paymentId });

        _isDeletingPayment = false;

        if (!result.IsSuccess)
        {
            _deletePaymentError = ErrorOf(result, "Sorry, the payment could not be deleted. Please try again later.");
            return;
        }

        _bill = result.Value;
        _confirmDeletePaymentId = null;
    }

    private static string MethodIcon(string method) => method switch
    {
        PaymentMethods.Cash => "fa-money-bill-wave",
        PaymentMethods.CardTerminal => "fa-credit-card",
        PaymentMethods.BankTransfer => "fa-building-columns",
        _ => "fa-globe",
    };

    // settling records no payment, so the admin is warned when something is still open
    private string SettleQuestion => _bill!.OutstandingBalance > 0
        ? $"{Format.Amount(_bill.OutstandingBalance)} is still outstanding. Close this bill anyway? It can't be changed afterwards."
        : "Close this bill? It can't be changed afterwards.";

    private void AskSettle()
    {
        _settleError = null;
        _confirmSettle = true;
    }

    private void KeepOpen()
    {
        if (!_isSettling)
            _confirmSettle = false;
    }

    private async Task SettleAsync()
    {
        _isSettling = true;
        _settleError = null;

        var result = await BillingService.SettleAsync(new BillingRequest.Settle { BookingId = BookingId });

        _isSettling = false;
        _confirmSettle = false;

        if (!result.IsSuccess)
        {
            _settleError = ErrorOf(result, "Sorry, the bill could not be settled. Please try again later.");
            return;
        }

        _bill = result.Value;
    }

    private void AskUndoSettlement()
    {
        _undoSettlementError = null;
        _confirmUndoSettlement = true;
    }

    private void KeepSettled()
    {
        if (!_isUndoingSettlement)
        {
            _confirmUndoSettlement = false;
            // the error of a failed undo no longer matches anything once the question is closed
            _undoSettlementError = null;
        }
    }

    private async Task UndoSettlementAsync()
    {
        _isUndoingSettlement = true;
        _undoSettlementError = null;

        var result = await BillingService.UndoSettlementAsync(new BillingRequest.UndoSettlement { BookingId = BookingId });

        _isUndoingSettlement = false;
        _confirmUndoSettlement = false;

        if (!result.IsSuccess)
        {
            _undoSettlementError = ErrorOf(result, "Sorry, the settlement could not be undone. Please try again later.");
            return;
        }

        _bill = result.Value;
    }

    // the server checks again, eg the booking was cancelled in another tab
    private static string ErrorOf(Result<BillingDto.Bill> result, string fallback)
        => result.ValidationErrors.Select(x => x.ErrorMessage)
            .Concat(result.Errors)
            .FirstOrDefault() ?? fallback;

    // css class of the balance, highlighted while something is still open
    private string BalanceClass => _bill!.OutstandingBalance switch
    {
        > 0 => "is-open",
        < 0 => "is-credit",
        _ => "is-settled",
    };

    private string BalanceLabel => _bill!.OutstandingBalance switch
    {
        > 0 => "Outstanding",
        < 0 => "Credit",
        _ => "Settled",
    };
}
