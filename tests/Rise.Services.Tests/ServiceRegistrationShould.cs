using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rise.Services.Email;
using Rise.Services.Payments;
using Rise.Services.Reviews;
using Rise.Shared.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Tests;

/// <summary>
/// tests for <see cref="ServiceCollectionExtensions.AddApplicationServices"/>
/// ! a service that is not registered compiles fine but crashes the endpoint at the first call
/// </summary>
public class ServiceRegistrationShould
{
    // ? no Email:SmtpHost, so the no-op email service is registered
    private static readonly IConfiguration EmptyConfiguration = new ConfigurationBuilder().Build();

    /// <summary>
    /// every service interface of the shared project has a server implementation registered
    /// </summary>
    [Fact]
    public void RegisterEveryServiceOfTheSharedProject()
    {
        var services = new ServiceCollection().AddApplicationServices(EmptyConfiguration);

        var serviceInterfaces = typeof(IBookingService).Assembly
            .GetTypes()
            .Where(type => type.IsInterface && type.Name.StartsWith('I') && type.Name.EndsWith("Service", StringComparison.Ordinal))
            .ToList();

        // ! guards the scan itself, an empty list would make the loop below pass without checking anything
        serviceInterfaces.Count.ShouldBeGreaterThan(10);

        foreach (var serviceInterface in serviceInterfaces)
        {
            services.ShouldContain(
                descriptor => descriptor.ServiceType == serviceInterface,
                $"{serviceInterface.Name} is not registered in AddApplicationServices");
        }
    }

    /// <summary>
    /// the stripe services live in the services project, they are needed by the payment endpoints
    /// </summary>
    [Theory]
    [InlineData(typeof(IStripePaymentGateway))]
    [InlineData(typeof(IStripeWebhookService))]
    public void RegisterTheStripeServices(Type serviceType)
    {
        var services = new ServiceCollection().AddApplicationServices(EmptyConfiguration);

        services.ShouldContain(descriptor => descriptor.ServiceType == serviceType);
    }

    /// <summary>
    /// ! the last registration wins, so exactly one, a second one would silently switch the emails off
    /// </summary>
    [Theory]
    [InlineData("smtp.example.com", "SmtpEmailService", "SmtpEmailService")]
    [InlineData("", "NullEmailService", "NullEmailSender")]
    public void SendEmailsOnlyWithAnSmtpHost(string smtpHost, string emailService, string emailSender)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Email:SmtpHost", smtpHost)])
            .Build();

        var services = new ServiceCollection().AddApplicationServices(configuration);

        services.Where(x => x.ServiceType == typeof(IEmailService)).ShouldHaveSingleItem().ImplementationType!.Name.ShouldBe(emailService);
        services.Where(x => x.ServiceType == typeof(IEmailSender)).ShouldHaveSingleItem().ImplementationType!.Name.ShouldBe(emailSender);
    }

    /// <summary>
    /// ? scoped means one instance per http request, so a service never shares its db context between two guests
    /// </summary>
    [Fact]
    public void GiveEachRequestItsOwnServices()
    {
        var services = new ServiceCollection().AddApplicationServices(EmptyConfiguration);

        var appServices = services
            .Where(descriptor => descriptor.ServiceType.Name.EndsWith("Service", StringComparison.Ordinal))
            .ToList();

        appServices.ShouldNotBeEmpty();
        appServices.ShouldAllBe(descriptor => descriptor.Lifetime == ServiceLifetime.Scoped);
    }

    /// <summary>
    /// ! an hour the clock never reaches would switch the review e-mails off without a word
    /// </summary>
    [Theory]
    [InlineData("24")]
    [InlineData("-1")]
    public void RefuseAReviewEmailHourOutsideTheDay(string hour)
    {
        using var provider = ProviderWithReviewEmailHour(hour);

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ReviewRequestOptions>>().Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("23")]
    public void AcceptAReviewEmailHourOfTheDay(string hour)
    {
        using var provider = ProviderWithReviewEmailHour(hour);

        provider.GetRequiredService<IOptions<ReviewRequestOptions>>().Value.SendFromHour.ShouldBe(int.Parse(hour));
    }

    // ! BindConfiguration reads IConfiguration from the container, the host registers it, here it is done by hand
    private static ServiceProvider ProviderWithReviewEmailHour(string hour)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("ReviewRequests:SendFromHour", hour)])
            .Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddApplicationServices(configuration)
            .BuildServiceProvider();
    }
}
