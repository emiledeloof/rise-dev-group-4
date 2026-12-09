using System.Reflection;
using System.Runtime.CompilerServices;
using FastEndpoints;
using NSubstitute;
using Rise.Shared.Identity;
using BookingsEndpoints = Rise.Server.Endpoints.Bookings;
using ContactEndpoints = Rise.Server.Endpoints.Contact;
using ContentEndpoints = Rise.Server.Endpoints.Content;
using ExtraServicesEndpoints = Rise.Server.Endpoints.ExtraServices;
using GuestsEndpoints = Rise.Server.Endpoints.Guests;
using MediaEndpoints = Rise.Server.Endpoints.Media;
using IdentityEndpoints = Rise.Server.Endpoints.Identity.Accounts;
using PaymentsEndpoints = Rise.Server.Endpoints.Payments;
using PromotionCodesEndpoints = Rise.Server.Endpoints.PromotionCodes;
using RoomsEndpoints = Rise.Server.Endpoints.Rooms;
using SettingsEndpoints = Rise.Server.Endpoints.Settings;
using LegalEndpoints = Rise.Server.Endpoints.Legal;
using SocialLinksEndpoints = Rise.Server.Endpoints.SocialLinks;
using ReviewsEndpoints = Rise.Server.Endpoints.Reviews;

namespace Rise.Services.Tests.Security;

/// <summary>
/// scans every endpoint of the server, so a new endpoint without a role is caught even if nobody adds it to a list
/// </summary>
public class AllEndpointsShould
{
    // * the only endpoints a visitor may call without an account
    private static readonly HashSet<Type> PublicEndpoints =
    [
        typeof(RoomsEndpoints.List),
        typeof(RoomsEndpoints.Detail),
        typeof(RoomsEndpoints.Available),
        typeof(ReviewsEndpoints.List),
        typeof(ExtraServicesEndpoints.Available),
        typeof(GuestsEndpoints.OnSitePaymentEligibility),
        typeof(BookingsEndpoints.Create),
        typeof(BookingsEndpoints.CreateCheckoutSession),
        typeof(BookingsEndpoints.DetailByCheckoutSession),
        typeof(BookingsEndpoints.GuestDetail),
        typeof(BookingsEndpoints.Confirmation),
        typeof(BookingsEndpoints.GuestCancel),
        typeof(ReviewsEndpoints.GuestCreate),
        typeof(PromotionCodesEndpoints.Validate),
        typeof(ContentEndpoints.GetPage),
        typeof(MediaEndpoints.Image),
        typeof(ContactEndpoints.Create),
        typeof(SettingsEndpoints.GetSiteSettings),
        typeof(SocialLinksEndpoints.Index),
        typeof(LegalEndpoints.Index),
        typeof(LegalEndpoints.Pdf),
        typeof(PaymentsEndpoints.StripeWebhook),
        typeof(IdentityEndpoints.Login),
    ];

    // * endpoints for any logged in user, they need a cookie but no role
    private static readonly HashSet<Type> LoggedInEndpoints =
    [
        typeof(IdentityEndpoints.Info),
        typeof(IdentityEndpoints.Logout),
    ];

    /// <summary>
    /// every endpoint that is not public or for any logged in user is for administrators only
    /// </summary>
    [Fact]
    public void LetOnlyAdministratorsUseEveryOtherEndpoint()
    {
        var adminEndpoints = AllEndpointTypes()
            .Where(type => !PublicEndpoints.Contains(type) && !LoggedInEndpoints.Contains(type))
            .ToList();

        // ! guards the scan itself, an empty list would make the loop below pass without checking anything
        adminEndpoints.Count.ShouldBeGreaterThan(40);

        foreach (var type in adminEndpoints)
        {
            var definition = Configured(type);

            // * the full name in the message tells which file to open when it fails
            definition.PreBuiltUserPolicies.ShouldNotBeNull($"{type.FullName} should be admin only");
            definition.PreBuiltUserPolicies.Distinct().ShouldBe([AppPolicies.AdministratorsOnly], customMessage: $"{type.FullName} should be admin only");
            definition.AnonymousVerbs.ShouldBeNull($"{type.FullName} should not allow anonymous calls");
        }
    }

    /// <summary>
    /// only the endpoints of the public list are open to visitors, a new anonymous endpoint has to be added there on purpose
    /// </summary>
    [Fact]
    public void AllowAnonymousCallsOnlyOnThePublicEndpoints()
    {
        foreach (var type in AllEndpointTypes())
        {
            var definition = Configured(type);
            var isAnonymous = definition.AnonymousVerbs is { Length: > 0 };

            isAnonymous.ShouldBe(PublicEndpoints.Contains(type), $"{type.FullName} anonymous access is not the expected one");
        }
    }

    /// <summary>
    /// info and logout need a logged in user but no role, a visitor gets a 401
    /// </summary>
    [Fact]
    public void AskALoggedInUserForTheAccountEndpoints()
    {
        foreach (var type in LoggedInEndpoints)
        {
            var definition = Configured(type);

            definition.AnonymousVerbs.ShouldBeNull($"{type.FullName} should need a logged in user");
            definition.AllowedRoles.ShouldBeNull($"{type.FullName} should not need a role");
            definition.PreBuiltUserPolicies.ShouldBeNull($"{type.FullName} should not need a policy");
        }
    }

    /// <summary>
    /// the lists above point to real endpoints, a renamed endpoint must be fixed here too
    /// </summary>
    [Fact]
    public void KnowEveryEndpointOfThePublicAndLoggedInLists()
    {
        var endpoints = AllEndpointTypes().ToHashSet();

        foreach (var type in PublicEndpoints.Concat(LoggedInEndpoints))
        {
            endpoints.ShouldContain(type);
        }
    }

    // every endpoint class of the server project
    private static IEnumerable<Type> AllEndpointTypes()
        => typeof(PaymentsEndpoints.StripeWebhook).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                && typeof(IEndpoint).IsAssignableFrom(type)
                && type.Namespace?.StartsWith("Rise.Server.Endpoints", StringComparison.Ordinal) == true);

    // creates the endpoint like fastendpoints does and runs its Configure method
    // ? Configure only sets routes and roles, so the dependencies are fakes that are never used
    private static EndpointDefinition Configured(Type type)
    {
        var constructor = type.GetConstructors().Single();
        var dependencies = constructor.GetParameters()
            .Select(parameter => FakeOf(parameter.ParameterType))
            .ToArray();

        var create = typeof(Factory)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method is { Name: nameof(Factory.Create), IsGenericMethodDefinition: true }
                && method.GetParameters() is [{ ParameterType.IsArray: true }])
            .MakeGenericMethod(type);

        var endpoint = (BaseEndpoint)create.Invoke(null, [dependencies])!;
        endpoint.Configure();
        return endpoint.Definition;
    }

    // an interface becomes an nsubstitute fake, a class like UserManager an empty object
    private static object FakeOf(Type type)
        => type.IsInterface
            ? Substitute.For([type], [])
            : RuntimeHelpers.GetUninitializedObject(type);
}
