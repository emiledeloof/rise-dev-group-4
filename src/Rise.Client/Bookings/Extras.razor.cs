using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.ExtraServices;

namespace Rise.Client.Bookings;

/// <summary>
/// 2nd step of the booking, between the rooms and the guest details: the guest adds optional extras, eg breakfast
/// the extras are kept in the <see cref="BookingDraft"/> and only saved with the booking on "Pay now"
/// </summary>
public partial class Extras : LocalizedComponentBase, IDisposable
{
    [Inject] public required BookingDraft Draft { get; set; }

    // client ExtraServiceService registered in Program.cs, calls the public extras endpoint
    [Inject] public required IExtraServiceService ExtraServiceService { get; set; }

    [Inject] public required NavigationManager Navigation { get; set; }

    // active extras from the api, null while loading
    private IReadOnlyList<ExtraServiceDto.Index>? _extras;

    private bool _loadFailed;

    // key = id of the extra, value = nights, guests or 0/1 picked, see ExtraServicePricing
    private readonly Dictionary<int, int> _quantities = [];

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += HandleLanguageChanged;

        // no room picked (eg page refresh), the page explains extras need a room, client decision 1/10
        if (!Draft.HasRooms || !await LoadExtrasAsync())
            return;

        // back from the guest form, show the extras picked before, the stay can be shorter now so cap them
        foreach (var picked in Draft.Extras)
        {
            var extra = _extras!.FirstOrDefault(e => e.Id == picked.ExtraServiceId);
            if (extra is not null)
                _quantities[extra.Id] = Math.Min(picked.Quantity, MaxOf(extra));
        }
    }

    // asks the api for the active extras in the language of the guest, false when the call failed
    private async Task<bool> LoadExtrasAsync()
    {
        var result = await ExtraServiceService.GetAvailableAsync();
        _loadFailed = !result.IsSuccess;

        // an extra already in the rate of every picked room is hidden, the server refuses it anyway
        _extras = result.IsSuccess ? result.Value.Services.Where(e => !Draft.IsIncludedInEveryRoom(e.Id)).ToList() : [];
        return result.IsSuccess;
    }

    // the names and descriptions come from the api in the language of the guest, so a new language needs a new call
    // * the quantities are kept, they are stored by the id of the extra
    private void HandleLanguageChanged(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            if (_extras is null)
                return;

            await LoadExtrasAsync();
            StateHasChanged();
        });

    /// <summary>
    /// stops listening to the language changes when the guest leaves the page
    /// </summary>
    public void Dispose() => TextProvider.LanguageChanged -= HandleLanguageChanged;

    private int MaxOf(ExtraServiceDto.Index extra)
        => ExtraServicePricing.MaxQuantity(extra.Cadence, extra.IsPerPerson, Draft.Nights, Draft.Adults);

    private int QuantityOf(ExtraServiceDto.Index extra) => _quantities.GetValueOrDefault(extra.Id);

    // +/- btns, never below 0 or above what the stay allows
    private void Change(ExtraServiceDto.Index extra, int delta)
        => _quantities[extra.Id] = Math.Clamp(QuantityOf(extra) + delta, 0, MaxOf(extra));

    private decimal TotalOf(ExtraServiceDto.Index extra)
        => ExtraServicePricing.Total(extra.Price, extra.Cadence, extra.IsPerPerson, QuantityOf(extra), Draft.Adults);

    // eg "per person, per night"
    private string PriceUnitOf(ExtraServiceDto.Index extra) => (extra.Cadence, extra.IsPerPerson) switch
    {
        (ChargeCadence.PerNight, true) => Text["PerPersonPerNight"],
        (ChargeCadence.PerNight, false) => Text["PerNight"],
        (_, true) => Text["PerPersonOnce"],
        _ => Text["PerStay"],
    };

    // what the number of the stepper means, eg "Nights (max 3) · 2 guests"
    private string LimitOf(ExtraServiceDto.Index extra) => (extra.Cadence, extra.IsPerPerson) switch
    {
        (ChargeCadence.PerNight, true) => $"{string.Format(Text["NightsMax"], MaxOf(extra))} · {Draft.Adults} {(Draft.Adults == 1 ? Text["Guest"] : Text["Guests"])}",
        (ChargeCadence.PerNight, false) => string.Format(Text["NightsMax"], MaxOf(extra)),
        (_, true) => string.Format(Text["GuestsMax"], MaxOf(extra)),
        _ => string.Format(Text["QuantityMax"], MaxOf(extra)),
    };

    // client decision 15/10: no breakfast on the arrival day, the per night extras start the day after
    private string FirstDayOf() => string.Format(Text["FromDayAfterArrival"], Draft.CheckIn!.Value.AddDays(1).ToString("ddd d MMM"));

    // line of the summary, eg "Breakfast × 3 nights"
    private string LabelOf(ExtraServiceDto.Index extra)
    {
        var quantity = QuantityOf(extra);
        return (extra.Cadence, extra.IsPerPerson) switch
        {
            (ChargeCadence.PerNight, _) => $"{extra.Name} × {quantity} {(quantity == 1 ? Text["Night"] : Text["Nights"])}",
            (_, true) => $"{extra.Name} × {quantity} {(quantity == 1 ? Text["Guest"] : Text["Guests"])}",
            _ => extra.Name,
        };
    }

    private IReadOnlyList<DraftExtra> Picked => (_extras ?? [])
        .Where(e => QuantityOf(e) > 0)
        .Select(e => new DraftExtra(e.Id, LabelOf(e), QuantityOf(e), TotalOf(e)))
        .ToList();

    private decimal Total => Draft.Rooms.Sum(r => r.TotalPrice) + Picked.Sum(e => e.TotalPrice);

    private void Continue()
    {
        Draft.SetExtras(Picked);
        Navigation.NavigateTo(Draft.IsSimulation ? "/booking/overview" : "/guests/create");
    }
}
