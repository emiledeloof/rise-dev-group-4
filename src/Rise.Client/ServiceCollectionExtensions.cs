using Microsoft.AspNetCore.Components.Authorization;
using Rise.Client.Amenities;
using Rise.Client.Billing;
using Rise.Client.Bookings;
using Rise.Client.Common;
using Rise.Client.Contact;
using Rise.Client.Content;
using Rise.Client.Email;
using Rise.Client.ExtraServices;
using Rise.Client.Guests;
using Rise.Client.Identity;
using Rise.Client.Invoice;
using Rise.Client.Media;
using Rise.Client.PromotionCodes;
using Rise.Client.RatePricing;
using Rise.Client.Rates;
using Rise.Client.RefundPolicies;
using Rise.Client.Reviews;
using Rise.Client.Rooms;
using Rise.Client.RoomTypes;
using Rise.Client.Settings;
using Rise.Client.Legal;
using Rise.Client.SocialLinks;
using Rise.Client.VatRates;
using Rise.Shared.Amenities;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Rise.Shared.Contact;
using Rise.Shared.Content;
using Rise.Shared.Email;
using Rise.Shared.ExtraServices;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.Invoice;
using Rise.Shared.Media;
using Rise.Shared.PromotionCodes;
using Rise.Shared.RatePricing;
using Rise.Shared.Rates;
using Rise.Shared.RefundPolicies;
using Rise.Shared.Reviews;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;
using Rise.Shared.Settings;
using Rise.Shared.Legal;
using Rise.Shared.SocialLinks;
using Rise.Shared.VatRates;
using Toolbelt.Blazor.Extensions.DependencyInjection;
using Toolbelt.Blazor.I18nText;

namespace Rise.Client;

/// <summary>
/// Registers client-side services, authentication, and typed HTTP API clients.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers UI, localization, authentication state, and per-tab client state services.
    /// In Blazor WebAssembly, <see cref="ServiceLifetime.Scoped"/> services live for the lifetime of the browser tab.
    /// </summary>
    public static IServiceCollection AddClientServices(this IServiceCollection services)
    {
        // Localization
        services.AddI18nText(options => options.PersistenceLevel = PersistanceLevel.SessionAndLocal);
        services.AddScoped<IAppTextProvider, AppTextProvider>();

        // Authorization and cookie-backed authentication state (one instance per browser tab)
        services.AddAuthorizationCore(options =>
            options.AddPolicy(AppPolicies.AdministratorsOnly, policy => policy.RequireRole(AppRoles.Administrator)));
        services.AddScoped<AuthenticationStateProvider, CookieAuthenticationStateProvider>();
        services.AddScoped(sp => (IAccountManager)sp.GetRequiredService<AuthenticationStateProvider>());

        // Non-HTTP client state kept across navigation within the browser tab
        services.AddScoped<IBookingDraftStore, SessionStorageBookingDraftStore>();
        services.AddScoped<BookingDraft>();
        services.AddScoped<ContentCache>();

        // Short feedback messages of the pages, shown by the ToastHost of the layouts
        services.AddScoped<ToastService>();

        return services;
    }

    /// <summary>
    /// Registers delegating handlers, shared HTTP client defaults, and typed backend API clients.
    /// </summary>
    public static IServiceCollection AddApiClients(this IServiceCollection services, Uri backendUrl)
    {
        // DelegatingHandlers must be Transient so IHttpClientFactory gives each handler pipeline its own instance.
        services.AddTransient<CookieHandler>();
        services.AddTransient<OfflineHandler>();

        // Shared defaults for all HttpClient instances: base API address + PWA offline response handler.
        services.ConfigureHttpClientDefaults(http =>
        {
            http.ConfigureHttpClient(client => client.BaseAddress = backendUrl);
            http.AddHttpMessageHandler<OfflineHandler>();
        });

        // Named HttpClient used exclusively by CookieAuthenticationStateProvider
        services.AddHttpClient("SecureApi")
            .AddHttpMessageHandler<CookieHandler>();

        // The room search is public; CookieHandler attaches the auth cookie so admins skip stay limits in manual bookings
        services.AddHttpClient<IRoomService, RoomService>().AddHttpMessageHandler<CookieHandler>();

        // Guest reviews are public, managing them is admin only, so the auth cookie is sent along
        services.AddHttpClient<IReviewService, ReviewService>().AddHttpMessageHandler<CookieHandler>();

        // Public endpoints (no auth cookie required)
        services.AddHttpClient<IBookingService, BookingService>();
        services.AddHttpClient<IContactService, ContactService>();
        services.AddHttpClient<ISiteSettingsService, SiteSettingsService>();

        // Authenticated / admin endpoints (CookieHandler attaches browser credentials and CSRF header)
        services.AddHttpClient<IAmenityService, AmenityService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IBillingService, BillingService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IBookingAdminService, BookingAdminService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IContactAdminService, ContactAdminService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IContentService, ContentService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IEmailTemplateService, EmailTemplateService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IExtraServiceService, ExtraServiceService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IGuestService, GuestService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IInvoiceService, InvoiceService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IMediaService, MediaService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IPromotionCodeService, PromotionCodeService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRatePricingService, RatePricingService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRateService, RateService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRefundPolicyService, RefundPolicyService>().AddHttpMessageHandler<CookieHandler>();
        // * the list is public (footer), create, edit and delete need the admin cookie
        services.AddHttpClient<ISocialLinkService, SocialLinkService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<ILegalDocumentService, LegalDocumentService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRoomAdminService, RoomAdminService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRoomClosureService, RoomClosureService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IRoomTypeService, RoomTypeService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<ISiteSettingsAdminService, SiteSettingsAdminService>().AddHttpMessageHandler<CookieHandler>();
        services.AddHttpClient<IVatRateService, VatRateService>().AddHttpMessageHandler<CookieHandler>();

        return services;
    }
}
