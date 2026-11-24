using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Search;

namespace Rise.Client.Components;

/// <summary>
/// Elegant guest and room selector component used inside the search bar.
/// Allows specifying the number of adult guests and requested rooms with increment/decrement buttons,
/// smoothly auto-adjusting rooms or guests to ensure valid capacity (at least 1 adult per room).
/// </summary>
public partial class GuestPicker : LocalizedComponentBase
{

    /// <summary>
    /// Current number of adult guests (two-way bindable via @bind-Value).
    /// </summary>
    [Parameter]
    public int Value { get; set; } = SearchRequest.StayPeriod.DefaultAdults;

    /// <summary>
    /// Event triggered when the guest count changes.
    /// </summary>
    [Parameter]
    public EventCallback<int> ValueChanged { get; set; }

    /// <summary>
    /// Minimum number of adults required (defaults to 1).
    /// </summary>
    [Parameter]
    public int Min { get; set; } = SearchRequest.StayPeriod.MinAdults;

    /// <summary>
    /// Maximum guest capacity (defaults to 6; non-positive values fall back to the default).
    /// </summary>
    [Parameter]
    public int Max { get; set; } = SearchRequest.StayPeriod.DefaultMaxAdults;

    /// <summary>
    /// Optional number of rooms requested (two-way bindable via @bind-Rooms).
    /// When provided, enables the rooms counter row and displays "Guests &amp; Rooms".
    /// </summary>
    [Parameter]
    public int? Rooms { get; set; }

    /// <summary>
    /// Event triggered when the room count changes.
    /// </summary>
    [Parameter]
    public EventCallback<int> RoomsChanged { get; set; }

    /// <summary>
    /// Minimum number of rooms required (defaults to 1).
    /// </summary>
    [Parameter]
    public int MinRooms { get; set; } = SearchRequest.StayPeriod.MinRooms;

    /// <summary>
    /// Maximum rooms available (defaults to 3; non-positive values fall back to the default).
    /// </summary>
    [Parameter]
    public int MaxRooms { get; set; } = SearchRequest.StayPeriod.DefaultMaxRooms;

    // Controls visibility of the dropdown counter panel
    /// <summary>
    /// Controls whether the dropdown counter panel is open.
    /// </summary>
    [Parameter]
    public bool? IsOpen { get; set; }

    /// <summary>
    /// Event triggered when the open state changes.
    /// </summary>
    [Parameter]
    public EventCallback<bool> IsOpenChanged { get; set; }

    private bool _internalIsOpen;
    private bool IsOpenValue => IsOpen ?? _internalIsOpen;

    private int EffectiveMaxAdults => Max > 0 ? Max : SearchRequest.StayPeriod.DefaultMaxAdults;

    private int EffectiveMaxRooms => MaxRooms > 0 ? MaxRooms : SearchRequest.StayPeriod.DefaultMaxRooms;

    /// <summary>
    /// Clamps guest and room counts if dynamic max values loaded from the database change.
    /// </summary>
    protected override void OnParametersSet()
    {
        if (Value > EffectiveMaxAdults)
        {
            Value = EffectiveMaxAdults;
            _ = ValueChanged.InvokeAsync(Value);
        }

        if (HasRooms && Rooms!.Value > EffectiveMaxRooms)
        {
            Rooms = EffectiveMaxRooms;
            _ = RoomsChanged.InvokeAsync(Rooms.Value);
        }
    }

    // Dynamic short notice displayed underneath the rooms row when an auto-adjustment occurs
    private string? _notice;

    // Maximum number of adult guests per room
    private const int MaxGuestsPerRoom = 2;

    // True when rooms row is enabled
    private bool HasRooms => Rooms.HasValue;

    // Disables increment on adults when reaching total estate capacity or max room capacity
    private bool CanIncreaseAdults =>
        Value < EffectiveMaxAdults &&
        (!HasRooms || Value < EffectiveMaxRooms * MaxGuestsPerRoom);

    // Disables decrement on adults only when reaching minimum
    private bool CanDecreaseAdults => Value > Min;

    // Disables decrement on rooms only when at minimum rooms
    private bool CanDecreaseRooms => HasRooms && Rooms!.Value > MinRooms;

    // Disables increment on rooms only when at maximum rooms
    private bool CanIncreaseRooms => HasRooms && Rooms!.Value < EffectiveMaxRooms;

    // Formatted label above the field
    private string LabelText => HasRooms ? Text["GuestsAndRooms"] : Text["GuestsLabel"];

    // Formatted display text (e.g., "2 Adults · 1 Room" or "2 Adults")
    private string FieldText => HasRooms
        ? $"{Value} {(Value == 1 ? Text["Adult"] : Text["Adults"])} · {Rooms!.Value} {(Rooms!.Value == 1 ? Text["RoomLabel"] : Text["RoomsLabel"])}"
        : (Value == 1 ? $"1 {Text["Adult"]}" : $"{Value} {Text["Adults"]}");

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
    }

    // Toggles the popup open or closed
    private void Toggle()
    {
        var newState = !IsOpenValue;
        _internalIsOpen = newState;
        if (IsOpenChanged.HasDelegate)
            _ = IsOpenChanged.InvokeAsync(newState);
        if (!newState)
            _notice = null;
    }

    // Closes the popup
    private void Close()
    {
        _internalIsOpen = false;
        if (IsOpenChanged.HasDelegate)
            _ = IsOpenChanged.InvokeAsync(false);
        _notice = null;
    }

    // Increments adults and smoothly auto-increases rooms if capacity requires it
    private async Task IncreaseAdults()
    {
        if (CanIncreaseAdults)
        {
            Value++;
            await ValueChanged.InvokeAsync(Value);

            // Auto-increase rooms if more guests than room capacity allows (max 2 per room)
            if (HasRooms && Value > Rooms!.Value * MaxGuestsPerRoom)
            {
                var newRooms = (int)Math.Ceiling(Value / (double)MaxGuestsPerRoom);
                var cappedRooms = Math.Min(EffectiveMaxRooms, newRooms);
                Rooms = cappedRooms;
                await RoomsChanged.InvokeAsync(cappedRooms);
                _notice = "Room added (max 2 guests/room)";
            }
            else
            {
                _notice = null;
            }
        }
    }

    // Decrements adults and smoothly auto-decreases rooms if adults fall below room count
    private async Task DecreaseAdults()
    {
        if (CanDecreaseAdults)
        {
            Value--;
            await ValueChanged.InvokeAsync(Value);

            // Auto-decrease rooms if adults fall below room count (at least 1 adult per room)
            if (HasRooms && Value < Rooms!.Value)
            {
                Rooms = Value;
                await RoomsChanged.InvokeAsync(Rooms.Value);
                _notice = "Room removed (min 1 adult/room)";
            }
            else
            {
                _notice = null;
            }
        }
    }

    // Increments rooms and smoothly auto-increases adults if at least 1 adult per room is required
    private async Task IncreaseRooms()
    {
        if (CanIncreaseRooms)
        {
            var newRooms = Rooms!.Value + 1;
            Rooms = newRooms;
            await RoomsChanged.InvokeAsync(newRooms);

            // Ensure at least 1 adult per room
            if (Value < newRooms)
            {
                Value = newRooms;
                await ValueChanged.InvokeAsync(Value);
                _notice = "Guest added (min 1 adult/room)";
            }
            else
            {
                _notice = null;
            }
        }
    }

    // Decrements rooms and smoothly auto-adjusts adults if they exceed the new room capacity
    private async Task DecreaseRooms()
    {
        if (CanDecreaseRooms)
        {
            var newRooms = Rooms!.Value - 1;
            Rooms = newRooms;
            await RoomsChanged.InvokeAsync(newRooms);

            // Ensure adults do not exceed capacity of fewer rooms (max 2 per room)
            var maxAllowed = newRooms * MaxGuestsPerRoom;
            if (Value > maxAllowed)
            {
                Value = maxAllowed;
                await ValueChanged.InvokeAsync(Value);
                _notice = "Guests adjusted (max 2 guests/room)";
            }
            else
            {
                _notice = null;
            }
        }
    }
}
