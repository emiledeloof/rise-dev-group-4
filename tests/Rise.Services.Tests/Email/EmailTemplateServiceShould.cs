using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Rise.Domain.Bookings;
using Rise.Domain.Email;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Shared.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

public class EmailTemplateServiceShould
{
    private const string BookingNumber = "20261001-SVM-000001";
    private const string GuestEmail = "jan@example.com";
    private const string AdminEmail = "admin@example.com";

    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();

    private static async Task<ApplicationDbContext> CreateDbContextAsync(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var db = new ApplicationDbContext(options);

        var template = new EmailTemplate(
            EmailTemplateKeys.BookingConfirmation,
            "Booking Confirmation",
            "Booking Confirmation – {BookingNumber}",
            "Dear {GuestName}, your booking is confirmed.",
            "Sent after payment confirmation.");

        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync();

        return db;
    }

    private EmailTemplateService CreateService(ApplicationDbContext db, string? smtpHost = "smtp.example.com")
        => new(
            db,
            new StoredEmailTemplateRenderer(db),
            _emailSender,
            [new BookingConfirmationTestValues(Substitute.For<IConfiguration>()), new RefundDecisionTestValues(), new BookingCancellationTestValues()],
            Options.Create(new EmailOptions { SmtpHost = smtpHost }));

    private static async Task AddBookingAsync(ApplicationDbContext db, string bookingNumber = BookingNumber)
    {
        var room = new Room($"R-{bookingNumber[^1]}", new RoomType("Garden Suite"));
        var rate = room.RoomType.AddRate("Flexible", 100m);
        var guest = new Guest("Jan Janssens", GuestEmail, "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking(bookingNumber, guest, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12), 2);
        booking.AddRoom(room, rate);
        db.Rooms.Add(room);
        db.Guests.Add(guest);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
    }

    private static EmailTemplateRequest.SendTest TestRequest(string key = EmailTemplateKeys.BookingConfirmation) => new()
    {
        Key = key,
        BookingNumber = BookingNumber,
        RecipientEmail = AdminEmail,
    };

    [Fact]
    public async Task GetAllTemplatesAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(GetAllTemplatesAsync));
        var service = CreateService(db);

        var result = await service.GetAllAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeEmpty();
        result.Value.First().Key.ShouldBe(EmailTemplateKeys.BookingConfirmation);
    }

    [Fact]
    public async Task GetTemplateByKeyWithPlaceholdersAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(GetTemplateByKeyWithPlaceholdersAsync));
        var service = CreateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.BookingConfirmation, "en");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Key.ShouldBe(EmailTemplateKeys.BookingConfirmation);
        result.Value.Placeholders.ShouldNotBeEmpty();
        result.Value.Placeholders.ShouldContain(p => p.Tag == BookingConfirmationPlaceholders.GuestName);
        result.Value.Placeholders.ShouldContain(p => p.Tag == BookingConfirmationPlaceholders.BookingNumber);
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownKeyAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnNotFoundForUnknownKeyAsync));
        var service = CreateService(db);

        var result = await service.GetByKeyAsync("NonExistentKey", "en");

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task EditTemplateAsync()
    {
        await using var db = await CreateDbContextAsync(nameof(EditTemplateAsync));
        var service = CreateService(db);
        var existing = await db.EmailTemplates.FirstAsync();

        var editRequest = new EmailTemplateRequest.Edit
        {
            Id = existing.Id,
            Subject = "Updated Subject – {BookingNumber}",
            Body = "Updated body for {GuestName}."
        };

        var result = await service.EditAsync(editRequest);

        result.IsSuccess.ShouldBeTrue();
        var updated = await db.EmailTemplates.FirstAsync(t => t.Id == existing.Id);
        updated.TranslationIn("en").Subject.ShouldBe("Updated Subject – {BookingNumber}");
        updated.TranslationIn("en").Body.ShouldBe("Updated body for {GuestName}.");
    }

    [Fact]
    public async Task EditOnlyTheChosenLanguage()
    {
        await using var db = await CreateDbContextAsync(nameof(EditOnlyTheChosenLanguage));
        var service = CreateService(db);
        var existing = await db.EmailTemplates.FirstAsync();
        var english = existing.TranslationIn("en").Subject;

        var result = await service.EditAsync(new EmailTemplateRequest.Edit
        {
            Id = existing.Id,
            Language = "fr",
            Subject = "Confirmation – {BookingNumber}",
            Body = "<p>Bonjour {GuestName}</p>"
        });

        result.IsSuccess.ShouldBeTrue();
        var fr = await service.GetByKeyAsync(existing.Key, "fr");
        fr.Value.Subject.ShouldBe("Confirmation – {BookingNumber}");
        fr.Value.IsFallback.ShouldBeFalse();
        var en = await service.GetByKeyAsync(existing.Key, "en");
        en.Value.Subject.ShouldBe(english);
    }

    [Fact]
    public async Task ReturnTheEnglishVersionForALanguageWithoutOne()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnTheEnglishVersionForALanguageWithoutOne));
        var service = CreateService(db);
        var existing = await db.EmailTemplates.FirstAsync();

        var result = await service.GetByKeyAsync(existing.Key, "it");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Language.ShouldBe("it");
        result.Value.IsFallback.ShouldBeTrue();
        result.Value.Subject.ShouldBe(existing.TranslationIn("en").Subject);
    }

    [Fact]
    public async Task RejectAnUnsupportedLanguage()
    {
        await using var db = await CreateDbContextAsync(nameof(RejectAnUnsupportedLanguage));
        var service = CreateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.BookingConfirmation, "es");

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
    }

    [Fact]
    public async Task ReturnRefundDecisionPlaceholders()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnRefundDecisionPlaceholders));
        db.EmailTemplates.Add(new EmailTemplate(
            EmailTemplateKeys.RefundDecision, "Refund Decision", "Subject", "Body", "Sent when rooms are cancelled."));
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.RefundDecision, "en");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Placeholders.Select(p => p.Tag).ShouldBe(RefundDecisionPlaceholders.All.Select(p => p.Tag));
    }

    [Theory]
    [InlineData(EmailTemplateKeys.BookingConfirmation)]
    [InlineData(EmailTemplateKeys.RefundDecision)]
    [InlineData(EmailTemplateKeys.BookingCancellation)]
    public async Task SendTestEmailToRecipientNotGuest(string key)
    {
        // only the confirmation is in the database, the other two fall back to their default text
        await using var db = await CreateDbContextAsync(nameof(SendTestEmailToRecipientNotGuest) + key);
        await AddBookingAsync(db);
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest(key));

        result.IsSuccess.ShouldBeTrue();
        await _emailSender.Received(1).SendAsync(
            AdminEmail, Arg.Any<string>(), Arg.Any<string>(), Arg.Is<string>(b => b.Contains("Jan Janssens")), Arg.Any<CancellationToken>());
        await _emailSender.DidNotReceive().SendAsync(
            GuestEmail, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PrefixSubjectWithTest()
    {
        await using var db = await CreateDbContextAsync(nameof(PrefixSubjectWithTest));
        await AddBookingAsync(db);
        var service = CreateService(db);

        await service.SendTestAsync(TestRequest());

        await _emailSender.Received(1).SendAsync(
            Arg.Any<string>(), Arg.Any<string>(), $"[TEST] Booking Confirmation – {BookingNumber}", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownBooking()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnNotFoundForUnknownBooking));
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest());

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnNotFoundForTemplateWithoutTestValues()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnNotFoundForTemplateWithoutTestValues));
        await AddBookingAsync(db);
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest("UnknownTemplate"));

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnErrorWhenSmtpNotConfigured()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnErrorWhenSmtpNotConfigured));
        await AddBookingAsync(db);
        var service = CreateService(db, smtpHost: null);

        var result = await service.SendTestAsync(TestRequest());

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Error);
        await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnErrorWhenSendingFails()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnErrorWhenSendingFails));
        await AddBookingAsync(db);
        _emailSender.SendAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("SMTP down")));
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest());

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Error);
    }

    [Fact]
    public async Task ReturnFirstBookingNumberAsTestDefault()
    {
        await using var db = await CreateDbContextAsync(nameof(ReturnFirstBookingNumberAsTestDefault));
        await AddBookingAsync(db, "20261001-SVM-000001");
        await AddBookingAsync(db, "20261002-SVM-000002");
        var service = CreateService(db);

        var result = await service.GetTestDefaultsAsync();

        result.Value.BookingNumber.ShouldBe("20261001-SVM-000001");
    }

    [Fact]
    public void HaveTestValuesForEveryTemplate()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration);
        services.AddApplicationServices(configuration);

        var keys = services.BuildServiceProvider().GetServices<IBookingEmailValues>().Select(x => x.TemplateKey);

        // a new template in DefaultEmailTemplates needs an IBookingEmailValues, or the admin can't send a test of it
        keys.ShouldBe(DefaultEmailTemplates.All().Select(t => t.Key), ignoreOrder: true);
    }
}
