using FastEndpoints;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Rise.Services.Payments;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Rise.Shared.Contact;
using Rise.Shared.Content;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.Invoice;
using Rise.Shared.RatePricing;
using Rise.Shared.Rates;
using Rise.Shared.Reviews;
using Rise.Shared.RefundPolicies;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;
using Rise.Shared.Settings;
using Rise.Shared.VatRates;
using BillingEndpoints = Rise.Server.Endpoints.Billing;
using BookingsEndpoints = Rise.Server.Endpoints.Bookings;
using ContactEndpoints = Rise.Server.Endpoints.Contact;
using ContentEndpoints = Rise.Server.Endpoints.Content;
using GuestsEndpoints = Rise.Server.Endpoints.Guests;
using InvoicesEndpoints = Rise.Server.Endpoints.Invoice;
using PaymentsEndpoints = Rise.Server.Endpoints.Payments;
using RatePricingEndpoints = Rise.Server.Endpoints.RatePricing;
using RatesEndpoints = Rise.Server.Endpoints.Rates;
using ReviewsEndpoints = Rise.Server.Endpoints.Reviews;
using RefundPoliciesEndpoints = Rise.Server.Endpoints.RefundPolicies;
using RoomsEndpoints = Rise.Server.Endpoints.Rooms;
using RoomTypesEndpoints = Rise.Server.Endpoints.RoomTypes;
using SettingsEndpoints = Rise.Server.Endpoints.Settings;
using VatRatesEndpoints = Rise.Server.Endpoints.VatRates;

namespace Rise.Services.Tests.Security;

/// <summary>
/// checks the access rights written in the Configure method of every endpoint,
/// so removing the policy or adding AllowAnonymous by mistake makes a test fail
/// </summary>
public class EndpointAccessShould
{
    /// <summary>
    /// every admin screen talks to these endpoints, a guest must never reach them
    /// </summary>
    [Fact]
    public void LetOnlyAdministratorsUseTheAdminEndpoints()
    {
        var adminEndpoints = new Dictionary<string, EndpointDefinition>
        {
            ["bill detail"] = Configured<BillingEndpoints.Detail>(Substitute.For<IBillingService>()),
            ["bill add line"] = Configured<BillingEndpoints.AddLine>(Substitute.For<IBillingService>()),
            ["bill edit line"] = Configured<BillingEndpoints.EditLine>(Substitute.For<IBillingService>()),
            ["bill delete line"] = Configured<BillingEndpoints.DeleteLine>(Substitute.For<IBillingService>()),
            ["bill payment link"] = Configured<BillingEndpoints.CreatePaymentLink>(Substitute.For<IBillingService>()),
            ["bill send payment link"] = Configured<BillingEndpoints.SendPaymentLink>(Substitute.For<IBillingService>()),
            ["booking list"] = Configured<BookingsEndpoints.Index>(Substitute.For<IBookingAdminService>()),
            ["guest list"] = Configured<GuestsEndpoints.Index>(Substitute.For<IGuestService>()),
            ["guest on site payment"] = Configured<GuestsEndpoints.SetOnSitePayment>(Substitute.For<IGuestService>()),
            // ! its 409 would tell an anonymous caller whether an email is a guest
            ["guest create"] = Configured<GuestsEndpoints.Create>(Substitute.For<IGuestService>()),
            ["booking detail"] = Configured<BookingsEndpoints.Detail>(Substitute.For<IBookingAdminService>()),
            ["booking summary"] = Configured<BookingsEndpoints.Summary>(Substitute.For<IBookingAdminService>()),
            ["booking cancel"] = Configured<BookingsEndpoints.Cancel>(Substitute.For<IBookingAdminService>()),
            ["booking decide refund"] = Configured<BookingsEndpoints.DecideRefund>(Substitute.For<IBookingAdminService>()),
            ["booking record refund"] = Configured<BookingsEndpoints.RecordRefund>(Substitute.For<IBookingAdminService>()),
            ["booking undo refund"] = Configured<BookingsEndpoints.UndoRefund>(Substitute.For<IBookingAdminService>()),
            ["booking matrix"] = Configured<BookingsEndpoints.Matrix>(Substitute.For<IBookingAdminService>()),
            ["booking matrix excel"] = Configured<BookingsEndpoints.MatrixExcel>(Substitute.For<IBookingAdminService>()),
            ["invoice list"] = Configured<InvoicesEndpoints.Index>(Substitute.For<IInvoiceService>()),
            ["rate pricing edit"] = Configured<RatePricingEndpoints.Edit>(Substitute.For<IRatePricingService>()),
            ["vat settings read"] = Configured<RatePricingEndpoints.GetSettings>(Substitute.For<IRatePricingService>()),
            ["vat settings update"] = Configured<RatePricingEndpoints.UpdateSettings>(Substitute.For<IRatePricingService>()),
            ["rate list"] = Configured<RatesEndpoints.Index>(Substitute.For<IRateService>()),
            ["rate create"] = Configured<RatesEndpoints.Create>(Substitute.For<IRateService>()),
            ["refund policy list"] = Configured<RefundPoliciesEndpoints.Index>(Substitute.For<IRefundPolicyService>()),
            ["refund policy create"] = Configured<RefundPoliciesEndpoints.Create>(Substitute.For<IRefundPolicyService>()),
            ["refund policy edit"] = Configured<RefundPoliciesEndpoints.Edit>(Substitute.For<IRefundPolicyService>()),
            ["refund policy delete"] = Configured<RefundPoliciesEndpoints.Delete>(Substitute.For<IRefundPolicyService>()),
            ["physical room list"] = Configured<RoomsEndpoints.AdminIndex>(Substitute.For<IRoomAdminService>()),
            ["physical room create"] = Configured<RoomsEndpoints.AdminCreate>(Substitute.For<IRoomAdminService>()),
            ["room type list"] = Configured<RoomTypesEndpoints.Index>(Substitute.For<IRoomTypeService>()),
            ["room type create"] = Configured<RoomTypesEndpoints.Create>(Substitute.For<IRoomTypeService>()),
            ["room type edit"] = Configured<RoomTypesEndpoints.Edit>(Substitute.For<IRoomTypeService>()),
            ["room type delete"] = Configured<RoomTypesEndpoints.Delete>(Substitute.For<IRoomTypeService>()),
            ["room type activate"] = Configured<RoomTypesEndpoints.Activate>(Substitute.For<IRoomTypeService>()),
            ["room type deactivate"] = Configured<RoomTypesEndpoints.Deactivate>(Substitute.For<IRoomTypeService>()),
            ["vat rate list"] = Configured<VatRatesEndpoints.Index>(Substitute.For<IVatRateService>()),
            ["vat rate create"] = Configured<VatRatesEndpoints.Create>(Substitute.For<IVatRateService>()),
            ["vat rate edit"] = Configured<VatRatesEndpoints.Edit>(Substitute.For<IVatRateService>()),
            ["vat rate delete"] = Configured<VatRatesEndpoints.Delete>(Substitute.For<IVatRateService>()),
            ["content pages"] = Configured<ContentEndpoints.Pages>(Substitute.For<IContentService>()),
            ["content update"] = Configured<ContentEndpoints.UpdatePage>(Substitute.For<IContentService>()),
            ["content reset"] = Configured<ContentEndpoints.ResetPage>(Substitute.For<IContentService>()),
            ["contact request list"] = Configured<ContactEndpoints.Index>(Substitute.For<IContactAdminService>()),
            ["contact request mark read"] = Configured<ContactEndpoints.MarkAsRead>(Substitute.For<IContactAdminService>()),
            ["contact request delete"] = Configured<ContactEndpoints.Delete>(Substitute.For<IContactAdminService>()),
            ["site settings update cin"] = Configured<SettingsEndpoints.UpdateCin>(Substitute.For<ISiteSettingsAdminService>()),
        };

        foreach (var (name, definition) in adminEndpoints)
        {
            // * the endpoint name in the message tells which file to open when it fails
            definition.PreBuiltUserPolicies.ShouldNotBeNull($"{name} should be admin only");
            definition.PreBuiltUserPolicies.Distinct().ShouldBe(new[] { AppPolicies.AdministratorsOnly }, customMessage: $"{name} should be admin only");
            definition.AnonymousVerbs.ShouldBeNull($"{name} should not allow anonymous calls");
        }
    }

    /// <summary>
    /// a visitor searches, books and pays without an account, these endpoints must stay open
    /// </summary>
    [Fact]
    public void LetVisitorsUseTheBookingFlowWithoutAnAccount()
    {
        var publicEndpoints = new Dictionary<string, EndpointDefinition>
        {
            ["room list"] = Configured<RoomsEndpoints.List>(Substitute.For<IRoomService>()),
            ["room detail"] = Configured<RoomsEndpoints.Detail>(Substitute.For<IRoomService>()),
            ["room search"] = Configured<RoomsEndpoints.Available>(Substitute.For<IRoomService>()),
            ["on site payment eligibility"] = Configured<GuestsEndpoints.OnSitePaymentEligibility>(Substitute.For<IGuestService>()),
            ["booking create"] = Configured<BookingsEndpoints.Create>(Substitute.For<IBookingService>()),
            ["checkout session create"] = Configured<BookingsEndpoints.CreateCheckoutSession>(Substitute.For<IBookingService>()),
            ["booking after payment"] = Configured<BookingsEndpoints.DetailByCheckoutSession>(Substitute.For<IBookingService>()),
            ["booking of a guest"] = Configured<BookingsEndpoints.GuestDetail>(Substitute.For<IBookingService>()),
            ["confirmation without stripe"] = Configured<BookingsEndpoints.Confirmation>(Substitute.For<IBookingService>()),
            ["cancel by a guest"] = Configured<BookingsEndpoints.GuestCancel>(Substitute.For<IBookingService>()),
            ["review by a guest"] = Configured<ReviewsEndpoints.GuestCreate>(Substitute.For<IReviewService>()),
            ["content get page"] = Configured<ContentEndpoints.GetPage>(Substitute.For<IContentService>()),
            ["contact request create"] = Configured<ContactEndpoints.Create>(Substitute.For<IContactService>()),
            ["site settings read"] = Configured<SettingsEndpoints.GetSiteSettings>(Substitute.For<ISiteSettingsService>()),
        };

        foreach (var (name, definition) in publicEndpoints)
        {
            definition.AnonymousVerbs.ShouldNotBeNull($"{name} should allow anonymous calls");
            definition.AnonymousVerbs.ShouldNotBeEmpty($"{name} should allow anonymous calls");
        }
    }

    /// <summary>
    /// stripe calls the webhook without a cookie, it is protected by its signature instead of a role
    /// </summary>
    [Fact]
    public void LetStripeCallTheWebhookWithoutAnAccount()
    {
        var definition = Configured<PaymentsEndpoints.StripeWebhook>(
            Substitute.For<IConfiguration>(),
            Substitute.For<IStripeWebhookService>(),
            Substitute.For<ILogger<PaymentsEndpoints.StripeWebhook>>());

        definition.AnonymousVerbs.ShouldNotBeNull();
        definition.AllowedRoles.ShouldBeNull();
    }

    // creates the endpoint like fastendpoints does and runs its Configure method
    private static EndpointDefinition Configured<TEndpoint>(params object[] dependencies)
        where TEndpoint : class, IEndpoint
    {
        var endpoint = Factory.Create<TEndpoint>(dependencies);
        ((BaseEndpoint)(object)endpoint).Configure();
        return endpoint.Definition;
    }
}
