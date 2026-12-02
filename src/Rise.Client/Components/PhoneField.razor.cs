using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Client.I18nText;

namespace Rise.Client.Components;

/// <summary>
/// phone field with a dropdown for the country code, use it in an EditForm with @bind-Value like InputText
/// the value stays one string, eg "+32 470 12 34 56", so the guest table and the validator don't change
/// extra attributes such as id or placeholder go to the number input
/// </summary>
public partial class PhoneField : InputBase<string>
{
    /// <summary>
    /// country codes of the dropdown, the countries our guests come from the most
    /// "Other" (empty dial) lets the guest type any code in the number field
    /// </summary>
    public static readonly IReadOnlyList<PhonePrefix> Prefixes =
    [
        new("BE", "+32"),
        new("NL", "+31"),
        new("FR", "+33"),
        new("DE", "+49"),
        new("IT", "+39"),
        new("PL", "+48"),
        new("LU", "+352"),
        new("CH", "+41"),
        new("AT", "+43"),
        new("ES", "+34"),
        new("GB", "+44"),
        new("US", "+1"),
    ];

    [Inject] private IAppTextProvider TextProvider { get; set; } = null!;

    private AppText Text { get; set; } = new();

    // chosen country code, "" when the guest picked other and types the code himself
    private string _dial = string.Empty;

    // false while the guest has not picked a code nor typed a number, the code then follows the site language
    private bool _dialChosen;

    // the number without the country code, as the guest typed it
    private string _national = string.Empty;

    // last value this field wrote, so a new value from outside (eg prefill) is split again
    private string? _lastValue;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        Text = await TextProvider.GetTextAsync(this);
        TextProvider.LanguageChanged += HandleLanguageChanged;
    }

    // the guest switched the language with the form open, an untouched code follows it (eg +32 to +33 in French)
    private void HandleLanguageChanged(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            Text = await TextProvider.GetTextAsync(this);
            StateHasChanged();
        });

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            TextProvider.LanguageChanged -= HandleLanguageChanged;

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (CurrentValue == _lastValue)
            return;

        _lastValue = CurrentValue;
        if (!string.IsNullOrWhiteSpace(CurrentValue))
        {
            (_dial, _national) = Split(CurrentValue);
            _dialChosen = true;
        }
    }

    // country code of the site language (eg +33 in French), see DefaultPhonePrefix in the i18n files
    private string DefaultDial =>
        Prefixes.Any(p => p.Dial == Text["DefaultPhonePrefix"]) ? Text["DefaultPhonePrefix"] : "+32";

    // code shown in the dropdown and put before the number
    private string CurrentDial => _dialChosen ? _dial : DefaultDial;

    private void OnDialChanged(ChangeEventArgs e)
    {
        _dial = e.Value?.ToString() ?? string.Empty;
        _dialChosen = true;
        Write();
    }

    private void OnNumberChanged(ChangeEventArgs e)
    {
        var typed = e.Value?.ToString()?.Trim() ?? string.Empty;

        // a full number, eg pasted or filled in by the browser, gives its own country code
        if (typed.StartsWith('+'))
        {
            (_dial, _national) = Split(typed);
            _dialChosen = true;
        }
        else
        {
            _national = typed;
        }

        // once a number is typed its code stays, even when the language changes after
        if (_national.Length > 0 && !_dialChosen)
        {
            _dial = DefaultDial;
            _dialChosen = true;
        }

        Write();
    }

    // puts the code and the number together in the bound value
    private void Write()
    {
        _lastValue = Combine(CurrentDial, _national);
        CurrentValueAsString = _lastValue;
    }

    /// <summary>
    /// "+32" and "0470 12 34 56" give "+32 470 12 34 56", empty when no number is typed so the required rule shows
    /// the 0 of the national format is dropped after a code, except for Italy where it is part of the number
    /// </summary>
    public static string Combine(string dial, string national)
    {
        var number = national.Trim();
        if (number.Length == 0)
            return string.Empty;

        if (dial.Length == 0)
            return number;

        if (dial != "+39" && number.StartsWith('0'))
            number = number[1..].TrimStart();

        return $"{dial} {number}";
    }

    /// <summary>
    /// "+32 470 12 34 56" gives ("+32", "470 12 34 56"), the longest known code wins (+352 before +3...)
    /// an unknown code or a number without + gives other ("") and the whole number
    /// </summary>
    public static (string Dial, string National) Split(string phone)
    {
        var number = phone.Trim();
        var prefix = Prefixes
            .Where(p => number.StartsWith(p.Dial, StringComparison.Ordinal))
            .OrderByDescending(p => p.Dial.Length)
            .FirstOrDefault();

        return prefix is null ? (string.Empty, number) : (prefix.Dial, number[prefix.Dial.Length..].Trim());
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = value ?? string.Empty;
        validationErrorMessage = null;
        return true;
    }
}

/// <summary>
/// one choice of the country code dropdown, eg BE and +32
/// </summary>
public sealed record PhonePrefix(string Country, string Dial);
