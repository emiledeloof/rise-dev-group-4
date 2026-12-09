using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Bookings;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Guests;

namespace Rise.Client.Guests;

/// <summary>
/// Code-behind class for the guest details page (<see cref="Create"/>), a step of the booking flow.
/// The details are kept in the <see cref="BookingDraft"/>; they are only saved with the booking on "Pay now".
/// </summary>
public partial class Create : LocalizedComponentBase, IDisposable
{

    /// <summary>
    /// The booking the guest is putting together, holds the picked rooms and receives the guest details.
    /// </summary>
    [Inject]
    public required BookingDraft Draft { get; set; }

    /// <summary>
    /// Navigation manager used to go to the next step of the booking.
    /// </summary>
    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    /// <summary>
    /// The form model bound to the EditForm. Validated by FluentValidation.
    /// </summary>
    protected GuestRequest.Create Model { get; set; } = new();

    /// <summary>
    /// Form state of <see cref="Model"/>, every changed field is kept in the draft so a detour doesn't lose it.
    /// </summary>
    protected EditContext EditContext { get; private set; } = default!;

    protected override void OnInitialized()
    {
        UseModel(new GuestRequest.Create());
    }

    /// <summary>
    /// True once the guest tried to continue with invalid fields, shows the error summary next to the button.
    /// </summary>
    protected bool IsErrorSummaryVisible { get; set; }

    /// <summary>
    /// "Your details" for the guest, "Guest details" when an admin fills in the form for a manual booking.
    /// </summary>
    private string PageHeading => Draft.IsManualBooking ? Text["GuestDetails"] : Text["GuestRegistration"];

    /// <summary>
    /// Sends the guest back to the search when no rooms are picked (e.g. after a page refresh),
    /// otherwise prefills the form with the details entered before.
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();

        if (!Draft.HasRooms)
        {
            NavigationManager.NavigateTo("/search");
            return;
        }

        // what was typed after the last "Continue" wins, eg the guest came back to change the e-mail
        if ((Draft.GuestInProgress ?? Draft.Guest) is { } guest)
        {
            // a copy, so unsaved edits don't change the submitted details
            UseModel(new GuestRequest.Create
            {
                FirstName = guest.FirstName,
                LastName = guest.LastName,
                Email = guest.Email,
                PhoneNumber = guest.PhoneNumber,
                AddressLine1 = guest.AddressLine1,
                AddressLine2 = guest.AddressLine2,
                Country = guest.Country,
            });
        }
    }

    private void UseModel(GuestRequest.Create model)
    {
        if (EditContext is not null)
            EditContext.OnFieldChanged -= KeepForm;

        Model = model;
        EditContext = new EditContext(Model);
        EditContext.OnFieldChanged += KeepForm;
    }

    private void KeepForm(object? sender, FieldChangedEventArgs e) => Draft.KeepGuestForm(Model);

    public void Dispose()
    {
        if (EditContext is not null)
            EditContext.OnFieldChanged -= KeepForm;
    }

    /// <summary>
    /// Called when the user submits the form and a FluentValidation rule fails.
    /// </summary>
    protected void ShowErrorSummary()
    {
        IsErrorSummaryVisible = true;
    }

    /// <summary>
    /// Called when the user submits the form and all client-side FluentValidation rules pass.
    /// Stores the details in the draft and continues to the booking overview.
    /// </summary>
    protected void Continue()
    {
        Draft.SetGuest(Model);
        NavigationManager.NavigateTo("/booking/overview");
    }
}
