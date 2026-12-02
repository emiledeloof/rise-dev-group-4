using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Radzen;
using Rise.Client;
using Rise.Client.Billing;
using Rise.Client.Common;
using Rise.Client.Content;
using Rise.Client.Amenities;
using Rise.Client.Bookings;
using Rise.Client.Guests;
using Rise.Client.Identity;
using Rise.Client.Invoice;
using Rise.Shared.Identity;
using Rise.Shared.Invoice;
using Rise.Client.Rooms;
using Rise.Client.Reviews;
using Rise.Shared.Reviews;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Rise.Shared.Content;
using Rise.Shared.Guests;
using Rise.Shared.Rooms;
using Rise.Client.Rates;
using Rise.Shared.Rates;
using Rise.Shared.RatePricing;
using Rise.Client.RatePricing;
using Toolbelt.Blazor.I18nText;
using Toolbelt.Blazor.Extensions.DependencyInjection;
using Rise.Client.RoomTypes;
using Rise.Shared.RoomTypes;
using Rise.Client.ExtraServices;
using Rise.Shared.ExtraServices;
using Rise.Client.RefundPolicies;
using Rise.Shared.RefundPolicies;
using Rise.Client.PromotionCodes;
using Rise.Shared.PromotionCodes;
using Rise.Shared.Amenities;
using Rise.Client.VatRates;
using Rise.Shared.VatRates;
using Rise.Client.Settings;
using Rise.Shared.Settings;

try
{
    var builder = WebAssemblyHostBuilder.CreateDefault(args);

    builder.RootComponents.Add<App>("#app");
    builder.RootComponents.Add<HeadOutlet>("head::after");


    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.BrowserConsole(outputTemplate: "[{Timestamp:HH:mm:ss}{Level:u3}]{Message:lj} {NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Starting web application");

    // register the cookie handler
    builder.Services.AddTransient<CookieHandler>();

    // pwa, every api client answers "offline" instead of throwing when the network is gone
    builder.Services.AddTransient<OfflineHandler>();
    builder.Services.ConfigureHttpClientDefaults(client => client.AddHttpMessageHandler<OfflineHandler>());

    // register i18n localization
    builder.Services.AddI18nText(options =>
    {
        options.PersistenceLevel = PersistanceLevel.SessionAndLocal;
    });
    builder.Services.AddScoped<IAppTextProvider, AppTextProvider>();

    // set up authorization
    builder.Services.AddAuthorizationCore(o => o.AddPolicy(AppPolicies.AdministratorsOnly, p => p.RequireRole(AppRoles.Administrator)));

    // register the custom state provider
    builder.Services.AddScoped<AuthenticationStateProvider, CookieAuthenticationStateProvider>();
    // register the account management interface
    builder.Services.AddScoped(sp => (IAccountManager)sp.GetRequiredService<AuthenticationStateProvider>());

    // the API is served from the same origin as the client (also in Docker), "BackendUrl" in wwwroot/appsettings.json can override it
    var backendUrl = new Uri(builder.Configuration["BackendUrl"] ?? builder.HostEnvironment.BaseAddress);

    // configure client for auth interactions
    builder.Services.AddHttpClient("SecureApi", opt => opt.BaseAddress = backendUrl)
        .AddHttpMessageHandler<CookieHandler>();

    // the room search is public, the auth cookie is sent so admins skip the stay limits in a manual booking
    builder.Services.AddHttpClient<IRoomService, RoomService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the guest reviews are public, managing them is admin only, so send the auth cookie along (ignored on anonymous endpoints)
    builder.Services.AddHttpClient<IReviewService, ReviewService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // booking creation, checkout, confirmation and guest lookup are public, no auth cookie needed
    builder.Services.AddHttpClient<IBookingService, BookingService>(client =>
    {
        client.BaseAddress = backendUrl;
    });

    // admin booking overview, calendar, detail, cancellation and refunds need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IBookingAdminService, BookingAdminService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the final bill is admin only, so send the auth cookie along
    builder.Services.AddHttpClient<IBillingService, BillingService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the booking the guest is putting together, kept until "Pay now"
    builder.Services.AddScoped<BookingDraft>();

    // the guest list needs the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IGuestService, GuestService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the invoice endpoint needs the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IInvoiceService, InvoiceService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    builder.Services.AddHttpClient<IRateService, RateService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the rate pricing endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IRatePricingService, RatePricingService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the refund policy endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IRefundPolicyService, RefundPolicyService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the extra service endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IExtraServiceService, ExtraServiceService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the room type endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IRoomTypeService, RoomTypeService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    builder.Services.AddHttpClient<IPromotionCodeService, PromotionCodeService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the amenity endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IAmenityService, AmenityService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the VAT rate endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IVatRateService, VatRateService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // site settings read is public (used in guest footer); updating CIN requires the admin role
    builder.Services.AddHttpClient<ISiteSettingsService, SiteSettingsService>(client =>
    {
        client.BaseAddress = backendUrl;
    });

    builder.Services.AddHttpClient<ISiteSettingsAdminService, SiteSettingsAdminService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // the admin room endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IRoomAdminService, RoomAdminService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // room closure endpoints need the admin role, so send the auth cookie along
    builder.Services.AddHttpClient<IRoomClosureService, RoomClosureService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    builder.Services.AddHttpClient<Rise.Shared.Email.IEmailTemplateService, Rise.Client.Email.EmailTemplateService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    builder.Services.AddScoped<ContentCache>();
    builder.Services.AddHttpClient<IContentService, ContentService>(client =>
    {
        client.BaseAddress = backendUrl;
    }).AddHttpMessageHandler<CookieHandler>();

    // radzen html editor for the email templates, its dialogs need the radzen services
    builder.Services.AddRadzenComponents();

    await builder.Build().RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "An exception occurred while creating the WASM host");
    throw;
}
