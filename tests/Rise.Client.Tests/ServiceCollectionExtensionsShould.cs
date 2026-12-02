using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using NSubstitute;
using Rise.Client.Bookings;
using Rise.Client.Common;
using Rise.Client.Content;
using Rise.Client.Identity;
using Rise.Shared.Bookings;
using Rise.Shared.Contact;
using Rise.Shared.Content;
using Rise.Shared.Email;
using Rise.Shared.Reviews;
using Rise.Shared.Rooms;
using Rise.Shared.Settings;
using Shouldly;

namespace Rise.Client;

public class ServiceCollectionExtensionsShould
{
    private static readonly Uri BackendUri = new("https://localhost:5001/");

    private static ServiceCollection CreateConfiguredServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IJSRuntime>());
        services.AddClientServices().AddApiClients(BackendUri);
        return services;
    }

    [Fact]
    public void RegisterDelegatingHandlersAsTransient()
    {
        var services = CreateConfiguredServices();

        services.ShouldContain(d => d.ServiceType == typeof(CookieHandler) && d.Lifetime == ServiceLifetime.Transient);
        services.ShouldContain(d => d.ServiceType == typeof(OfflineHandler) && d.Lifetime == ServiceLifetime.Transient);
    }

    [Theory]
    [InlineData(typeof(BookingDraft))]
    [InlineData(typeof(ContentCache))]
    [InlineData(typeof(IAppTextProvider))]
    [InlineData(typeof(AuthenticationStateProvider))]
    [InlineData(typeof(IAccountManager))]
    public void RegisterTabLifetimeClientServicesAsScoped(Type serviceType)
    {
        var services = CreateConfiguredServices();

        services.ShouldContain(d => d.ServiceType == serviceType && d.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public async Task ResolveAccountManagerToSameInstanceAsAuthenticationStateProvider()
    {
        var services = CreateConfiguredServices();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var authStateProvider = scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>();
        var accountManager = scope.ServiceProvider.GetRequiredService<IAccountManager>();

        accountManager.ShouldBeSameAs(authStateProvider);
    }

    [Fact]
    public async Task ConfigureSharedBaseAddressViaDefaultsForHttpClients()
    {
        var services = CreateConfiguredServices();
        await using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();

        using var secureClient = factory.CreateClient("SecureApi");
        using var roomClient = factory.CreateClient(nameof(IRoomService));

        secureClient.BaseAddress.ShouldBe(BackendUri);
        roomClient.BaseAddress.ShouldBe(BackendUri);
    }

    [Fact]
    public async Task ResolveRegisteredTypedApiClients()
    {
        var services = CreateConfiguredServices();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IRoomService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IBookingService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IBookingAdminService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IContactService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IContactAdminService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IReviewService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<ISiteSettingsService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<ISiteSettingsAdminService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IEmailTemplateService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IContentService>().ShouldNotBeNull();
    }
}
