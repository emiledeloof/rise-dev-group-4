using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Email;

[Collection(DatabaseCollection.Name)]
public class SmtpEmailServiceIntegrationShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [MailpitFact]
    public async Task SendRealEmailToMailpitIfRunning()
    {
        var host = Environment.GetEnvironmentVariable(MailpitFactAttribute.HostVariable)!;

        var options = Options.Create(new EmailOptions
        {
            SmtpHost = host,
            SmtpPort = 1025,
            UseSsl = false,
            FromAddress = "reservations@rise-hotel.example.com",
            FromName = "Rise Hotel",
        });

        await using var db = database.CreateDbContext();
        var service = new SmtpEmailService(options, new StoredEmailTemplateRenderer(db));

        var email = new BookingConfirmationEmail
        {
            BookingNumber = "20261030-SVM-999999",
            GuestName = "Maria Silva",
            GuestEmail = "MariaSilva@gmail.com",
            CheckIn = new DateOnly(2026, 11, 1),
            CheckOut = new DateOnly(2026, 11, 4),
            Nights = 3,
            Adults = 2,
            TotalAmount = 327.00m,
            Rooms = new List<BookingConfirmationRoom>
            {
                new()
                {
                    RoomNumber = "102",
                    RoomName = "Double Room Deluxe",
                    RateName = "Flexible Rate",
                    PricePerNight = 109.00m,
                    Total = 327.00m
                }
            }
        };

        await Should.NotThrowAsync(() => service.SendBookingConfirmationAsync(email));
    }
}

/// <summary>
/// ! a test that returns early is reported as passed, so without mailpit it is reported as skipped instead
/// </summary>
public sealed class MailpitFactAttribute : FactAttribute
{
    public const string HostVariable = "MAILPIT_HOST";

    public MailpitFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable)))
            Skip = $"needs a running mailpit, set {HostVariable} to run it";
    }
}
