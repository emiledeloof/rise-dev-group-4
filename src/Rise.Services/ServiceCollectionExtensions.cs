using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rise.Persistence;

using Rise.Services.Billing;
using Rise.Services.Bookings;
using Rise.Services.Contact;
using Rise.Services.Content;
using Rise.Services.ExtraServices;
using Rise.Services.Email;
using Rise.Services.Guests;
using Rise.Services.Invoice;
using Rise.Services.Media;
using Rise.Services.Payments;
using Rise.Services.Rates;
using Rise.Services.RefundPolicies;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Rise.Shared.Contact;
using Rise.Shared.Content;
using Rise.Shared.Email;
using Rise.Shared.ExtraServices;
using Rise.Shared.Guests;
using Rise.Shared.Invoice;
using Rise.Shared.Media;
using Rise.Services.Legal;
using Rise.Shared.Legal;
using Rise.Services.SocialLinks;
using Rise.Shared.SocialLinks;
using Rise.Services.Rooms;
using Rise.Shared.Rates;
using Rise.Shared.RefundPolicies;
using Rise.Shared.Rooms;
using Rise.Services.RatePricing;
using Rise.Shared.RatePricing;
using Rise.Services.RoomTypes;
using Rise.Shared.RoomTypes;
using Rise.Services.PromotionCodes;
using Rise.Shared.PromotionCodes;
using Rise.Services.Amenities;
using Rise.Services.VatRates;
using Rise.Shared.VatRates;
using Rise.Shared.Amenities;
using Rise.Services.Settings;
using Rise.Shared.Settings;
using Rise.Services.Reviews;
using Rise.Services.Reviews.Google;
using Rise.Shared.Reviews;
using Rise.Services.Translation;

namespace Rise.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IContactAdminService, ContactAdminService>();
        services.AddScoped<IContactService, ContactService>();
        services.AddScoped<IBookingAdminService, BookingAdminService>();
        services.AddScoped<IContentService, ContentService>();
        services.AddScoped<IGuestService, GuestService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IMediaService, MediaService>();
        services.AddScoped<ISocialLinkService, SocialLinkService>();
        services.AddScoped<ILegalDocumentService, LegalDocumentService>();
        services.AddScoped<LegalDocumentReader>();
        services.AddScoped<MediaFileReader>();
        services.AddScoped<IStripePaymentGateway, StripePaymentGateway>();
        services.AddScoped<IStripeWebhookService, StripeWebhookService>();
        services.AddScoped<IRateService, RateService>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IRatePricingService, RatePricingService>();
        services.AddScoped<StoredEmailTemplateRenderer>();
        services.AddScoped<IRefundPolicyService, RefundPolicyService>();
        services
            .AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Register SmtpEmailService only when a host is configured; fall back to the no-ops
        // so the app starts cleanly in CI or local dev without an SMTP server.
        var emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>();
        if (!string.IsNullOrWhiteSpace(emailOptions?.SmtpHost))
        {
            services.AddScoped<IEmailService, SmtpEmailService>();
            services.AddScoped<IEmailSender, SmtpEmailService>();
        }
        else
        {
            services.AddScoped<IEmailService, NullEmailService>();
            services.AddScoped<IEmailSender, NullEmailSender>();
        }
        services.AddScoped<IRoomTypeService, RoomTypeService>();
        services.AddScoped<IExtraServiceService, ExtraServiceService>();
        services.AddScoped<IPromotionCodeService, PromotionCodeService>();
        services.AddScoped<IRoomAdminService, RoomAdminService>();
        services.AddScoped<IRoomClosureService, RoomClosureService>();
        services.AddScoped<IAmenityService, AmenityService>();
        services.AddScoped<IVatRateService, VatRateService>();
        services.AddScoped<ISiteSettingsService, SiteSettingsService>();
        services.AddScoped<ISiteSettingsAdminService, SiteSettingsService>();
        services.AddScoped<IReviewService, ReviewService>();

        // Google reviews: the PlaceId and the secret ApiKey come from the configuration, without them the sync stays off
        services
            .AddOptions<GooglePlacesOptions>()
            .BindConfiguration(GooglePlacesOptions.SectionName);
        services.AddHttpClient<IGooglePlacesClient, GooglePlacesClient>(client =>
        {
            client.BaseAddress = new Uri(GooglePlacesClient.BaseAddress);
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IReviewSyncService, ReviewSyncService>();

        // machine translation of the email templates and the content pages: the secret ApiKey comes from the configuration, without it translating answers with an error
        services
            .AddOptions<AzureTranslatorOptions>()
            .BindConfiguration(AzureTranslatorOptions.SectionName);
        services.AddHttpClient<ITextTranslator, AzureTextTranslator>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AzureTranslatorOptions>>().Value.Endpoint);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // the review e-mail the day after the stay, sent by the ReviewRequestWorker of the server
        services
            .AddOptions<ReviewRequestOptions>()
            .BindConfiguration(ReviewRequestOptions.SectionName)
            // ! an hour of 24 or more would silently never send, so the server refuses to start with it
            .Validate(o => o.SendFromHour is >= 0 and <= 23, $"{ReviewRequestOptions.SectionName}:SendFromHour must be an hour between 0 and 23.")
            .ValidateOnStart();
        services.AddScoped<IReviewRequestService, ReviewRequestService>();
        services.AddScoped<Rise.Shared.Email.IEmailTemplateService, Rise.Services.Email.EmailTemplateService>();
        services.AddScoped<BookingCancellationMailer>();
        services.AddScoped<BookingConfirmationMailer>();
        services.AddScoped<PaymentLinkMailer>();
        services.AddScoped<PaymentLinkExpiryService>();
        // one per email template, the test email of a template needs its values
        services.AddSingleton<IBookingEmailValues, BookingConfirmationTestValues>();
        services.AddSingleton<IBookingEmailValues>(sp => new BookingConfirmationTestValues(
            sp.GetRequiredService<IConfiguration>(), EmailTemplateKeys.BookingConfirmationPayOnSite));
        services.AddSingleton<IBookingEmailValues, RefundDecisionTestValues>();
        services.AddSingleton<IBookingEmailValues, BookingCancellationTestValues>();
        services.AddSingleton<IBookingEmailValues, PaymentLinkTestValues>();
        services.AddSingleton<IBookingEmailValues, ReviewRequestTestValues>();
        services.AddTransient<DbSeeder>();

        // Add other application services here.
        return services;
    }
}