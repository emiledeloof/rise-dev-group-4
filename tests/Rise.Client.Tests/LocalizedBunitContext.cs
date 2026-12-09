using Rise.Client.Common;
using Rise.Client.Contact;
using Rise.Client.I18nText;
using Rise.Client.Settings;
using Rise.Client.Legal;
using Rise.Client.SocialLinks;
using Rise.Client.VatRates;
using Rise.Shared.Contact;
using Rise.Shared.Settings;
using Rise.Shared.Legal;
using Rise.Shared.SocialLinks;
using Rise.Shared.VatRates;
using System.Reflection;
using System.Text.Json;

namespace Rise.Client;

public abstract class BunitContext : global::Bunit.BunitContext
{
    protected BunitContext()
    {
        Services.AddSingleton<IAppTextProvider, TestAppTextProvider>();
        // the admin pages with a VAT select load the rates, a test registers its own fake to change them
        Services.AddSingleton<IVatRateService>(new FakeVatRateService());
        Services.AddSingleton<IContactAdminService>(new FakeContactAdminService());
        Services.AddSingleton<IContactService>(new FakeContactService());
        var siteSettings = new FakeSiteSettingsService();
        Services.AddSingleton<ISiteSettingsService>(siteSettings);
        Services.AddSingleton<ISiteSettingsAdminService>(siteSettings);
        // the footer of every layout reads the social links
        Services.AddSingleton<ISocialLinkService>(new FakeSocialLinkService());
        // the privacy and terms pages read the legal pdfs
        Services.AddSingleton<ILegalDocumentService>(new FakeLegalDocumentService());
    }
}

internal sealed class TestAppTextProvider : IAppTextProvider
{
    public event EventHandler? LanguageChanged;

    /// <summary>
    /// lets a test act as if the guest picked an other language
    /// </summary>
    public void RaiseLanguageChanged() => LanguageChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// language the guest picked, a test changes it then calls <see cref="RaiseLanguageChanged"/>
    /// </summary>
    public string Language { get; set; } = "en";

    public Task<string> GetCurrentLanguageAsync() => Task.FromResult(Language);

    public Task<AppText> GetTextAsync(Microsoft.AspNetCore.Components.ComponentBase component)
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "../../../../../src/Rise.Client/i18ntext/AppText.en.json"));
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var text = new AppText();

        foreach (var property in document.RootElement.EnumerateObject())
        {
            typeof(AppText)
                .GetField(property.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(text, property.Value.GetString());
        }

        return Task.FromResult(text);
    }
}
