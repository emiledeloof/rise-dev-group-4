using Ardalis.Result;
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
using Rise.Persistence.Seeding.EmailTemplates;
using Rise.Services.Email;
using Rise.Services.Translation;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

[Collection(DatabaseCollection.Name)]
public class EmailTemplateServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private const string BookingNumber = "20261001-SVM-000001";
    private const string GuestEmail = "jan@example.com";
    private const string AdminEmail = "admin@example.com";

    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITextTranslator _translator = CreateTranslator();

    // "translates" by putting the target language in front of every text, the placeholders stay as they are
    private static ITextTranslator CreateTranslator()
    {
        var translator = Substitute.For<ITextTranslator>();
        translator.TranslateHtmlAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(call => Prefixed(call.ArgAt<IReadOnlyList<string>>(0), call.ArgAt<IReadOnlyList<string>>(2)));
        return translator;
    }

    private static Result<IReadOnlyDictionary<string, IReadOnlyList<string>>> Prefixed(IReadOnlyList<string> texts, IReadOnlyList<string> targets)
        => Result.Success<IReadOnlyDictionary<string, IReadOnlyList<string>>>(targets.ToDictionary(
            target => target, IReadOnlyList<string> (target) => texts.Select(t => $"[{target}] {t}").ToList()));

    private async Task<ApplicationDbContext> CreateDbContextAsync()
    {
        var db = database.CreateDbContext();

        var template = new EmailTemplate(
            EmailTemplateKeys.BookingConfirmation,
            "Booking Confirmation",
            "Booking Confirmation – {BookingNumber}",
            "Dear {GuestName}, your booking is confirmed.",
            "Sent after payment confirmation.");

        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync();
        // the service must load what it needs from the database, not reuse the tracked entities
        db.ChangeTracker.Clear();

        return db;
    }

    private EmailTemplateService CreateService(ApplicationDbContext db, string? smtpHost = "smtp.example.com")
        => new(
            db,
            new StoredEmailTemplateRenderer(db),
            _emailSender,
            [new BookingConfirmationTestValues(Substitute.For<IConfiguration>()), new RefundDecisionTestValues(), new BookingCancellationTestValues(), new ReviewRequestTestValues(Substitute.For<IConfiguration>())],
            Options.Create(new EmailOptions { SmtpHost = smtpHost }),
            _translator);

    private static async Task AddBookingAsync(ApplicationDbContext db, string bookingNumber = BookingNumber)
    {
        var room = new Room($"R-{bookingNumber[^1]}", new RoomType("Garden Suite"));
        var rate = room.RoomType.AddRate("Flexible", 100m);
        // ! the guest email is unique in the database, so an extra booking gets its own guest
        var email = bookingNumber == BookingNumber ? GuestEmail : $"guest-{bookingNumber}@example.com";
        var guest = new Guest("Jan Janssens", email, "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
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
        await using var db = await CreateDbContextAsync();
        var service = CreateService(db);

        var result = await service.GetAllAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeEmpty();
        result.Value.First().Key.ShouldBe(EmailTemplateKeys.BookingConfirmation);
    }

    [Fact]
    public async Task GetTemplateByKeyWithPlaceholdersAsync()
    {
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
        var service = CreateService(db);

        var result = await service.GetByKeyAsync("NonExistentKey", "en");

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task EditTemplateAsync()
    {
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
        var service = CreateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.BookingConfirmation, "es");

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
    }

    private static async Task<EmailTemplate> AddReviewRequestTemplateAsync(ApplicationDbContext db)
    {
        var template = new EmailTemplate(EmailTemplateKeys.ReviewRequest, "Review Request",
            "How was your stay?", "<p>Dear {GuestName}</p>{ReviewLink}", "Sent the day after the stay.");
        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return template;
    }

    [Fact]
    public async Task RefuseAReviewRequestWithoutTheReviewLink()
    {
        await using var db = await CreateDbContextAsync();
        var template = await AddReviewRequestTemplateAsync(db);
        var service = CreateService(db);

        var result = await service.EditAsync(new EmailTemplateRequest.Edit
        {
            Id = template.Id,
            Language = "nl",
            Subject = "Hoe was uw verblijf?",
            Body = "<p>Beste {GuestName}, laat een beoordeling achter.</p>"
        });

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldContain(ReviewRequestPlaceholders.ReviewLink);
        await using var check = database.CreateDbContext();
        (await check.EmailTemplates.SingleAsync(t => t.Id == template.Id)).HasTranslation("nl").ShouldBeFalse();
    }

    [Fact]
    public async Task SaveAReviewRequestThatKeepsTheReviewLink()
    {
        await using var db = await CreateDbContextAsync();
        var template = await AddReviewRequestTemplateAsync(db);
        var service = CreateService(db);

        var result = await service.EditAsync(new EmailTemplateRequest.Edit
        {
            Id = template.Id,
            Subject = "We would love your opinion",
            Body = "<p>Dear {GuestName}, tell us about your stay.</p><p>{ReviewLink}</p>"
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnReviewRequestPlaceholders()
    {
        await using var db = await CreateDbContextAsync();
        await AddReviewRequestTemplateAsync(db);
        var service = CreateService(db);

        var result = await service.GetByKeyAsync(EmailTemplateKeys.ReviewRequest, "en");

        result.Value.Placeholders.Select(p => p.Tag).ShouldBe(ReviewRequestPlaceholders.All.Select(p => p.Tag));
    }

    [Fact]
    public async Task ReturnRefundDecisionPlaceholders()
    {
        await using var db = await CreateDbContextAsync();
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
    [InlineData(EmailTemplateKeys.ReviewRequest)]
    public async Task SendTestEmailToRecipientNotGuest(string key)
    {
        // only the confirmation is in the database, the others fall back to their default text
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
        await AddBookingAsync(db);
        var service = CreateService(db);

        await service.SendTestAsync(TestRequest());

        await _emailSender.Received(1).SendAsync(
            Arg.Any<string>(), Arg.Any<string>(), $"[TEST] Booking Confirmation – {BookingNumber}", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownBooking()
    {
        await using var db = await CreateDbContextAsync();
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest());

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnNotFoundForTemplateWithoutTestValues()
    {
        await using var db = await CreateDbContextAsync();
        await AddBookingAsync(db);
        var service = CreateService(db);

        var result = await service.SendTestAsync(TestRequest("UnknownTemplate"));

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnErrorWhenSmtpNotConfigured()
    {
        await using var db = await CreateDbContextAsync();
        await AddBookingAsync(db);
        var service = CreateService(db, smtpHost: null);

        var result = await service.SendTestAsync(TestRequest());

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.Error);
        await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnErrorWhenSendingFails()
    {
        await using var db = await CreateDbContextAsync();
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
        await using var db = await CreateDbContextAsync();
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

    private async Task<EmailTemplate> LoadTemplateAsync()
    {
        await using var db = database.CreateDbContext();
        return await db.EmailTemplates.AsNoTracking().SingleAsync();
    }

    [Fact]
    public async Task TranslateIntoAllOtherLanguages()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;

        var result = await CreateService(db).TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "en" });

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(["nl", "fr", "de", "it", "pl"]);
        var template = await LoadTemplateAsync();
        template.Translations.Count.ShouldBe(6);
        template.TranslationIn("nl").Subject.ShouldBe("[nl] Booking Confirmation – {BookingNumber}");
        template.TranslationIn("pl").Body.ShouldBe("[pl] Dear {GuestName}, your booking is confirmed.");
        template.TranslationIn("en").Subject.ShouldBe("Booking Confirmation – {BookingNumber}");
    }

    [Fact]
    public async Task TranslateFromTheChosenLanguage()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;
        var service = CreateService(db);
        await service.EditAsync(new EmailTemplateRequest.Edit
        {
            Id = id,
            Language = "fr",
            Subject = "Réservation {BookingNumber}",
            Body = "<p>Bonjour {GuestName}</p>"
        });
        db.ChangeTracker.Clear();

        var result = await service.TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "fr" });

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotContain("fr");
        var template = await LoadTemplateAsync();
        template.TranslationIn("en").Subject.ShouldBe("[en] Réservation {BookingNumber}");
        template.TranslationIn("fr").Subject.ShouldBe("Réservation {BookingNumber}");
        await _translator.Received(1).TranslateHtmlAsync(
            Arg.Any<IReadOnlyList<string>>(), "fr", Arg.Is<IReadOnlyList<string>>(to => to.Contains("en") && !to.Contains("fr")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task KeepExistingTextWhenTranslatorFails()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;
        // the translation fails: nothing may be saved
        _translator.TranslateHtmlAsync(Arg.Any<IReadOnlyList<string>>(), "en", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Error());

        var result = await CreateService(db).TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "en" });

        result.Status.ShouldBe(ResultStatus.Error);
        (await LoadTemplateAsync()).Translations.Select(t => t.Language).ShouldBe(["en"]);
    }

    [Fact]
    public async Task RejectTranslationThatLosesAPlaceholder()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;
        // German loses {BookingNumber}, the other languages are fine
        _translator.TranslateHtmlAsync(Arg.Any<IReadOnlyList<string>>(), "en", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var translations = new Dictionary<string, IReadOnlyList<string>>(
                    Prefixed(call.ArgAt<IReadOnlyList<string>>(0), call.ArgAt<IReadOnlyList<string>>(2)).Value)
                {
                    ["de"] = ["Buchung {Buchungsnummer}", "Liebe {GuestName}"],
                };
                return Result.Success<IReadOnlyDictionary<string, IReadOnlyList<string>>>(translations);
            });

        var result = await CreateService(db).TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "en" });

        result.Status.ShouldBe(ResultStatus.Error);
        result.Errors.Single().ShouldContain("{BookingNumber}");
        (await LoadTemplateAsync()).Translations.Count.ShouldBe(1);
    }

    [Fact]
    public async Task RejectALanguageWithoutItsOwnVersion()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;

        var result = await CreateService(db).TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "it" });

        result.Status.ShouldBe(ResultStatus.Invalid);
        await _translator.DidNotReceiveWithAnyArgs().TranslateHtmlAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnNotFoundWhenTranslatingAnUnknownTemplate()
    {
        await using var db = await CreateDbContextAsync();

        var result = await CreateService(db).TranslateAsync(new EmailTemplateRequest.Translate { Id = 999, Language = "en" });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task EditAfterTranslationChangesOnlyOneLanguage()
    {
        await using var db = await CreateDbContextAsync();
        var id = (await db.EmailTemplates.AsNoTracking().SingleAsync()).Id;
        var service = CreateService(db);
        await service.TranslateAsync(new EmailTemplateRequest.Translate { Id = id, Language = "en" });
        db.ChangeTracker.Clear();

        await service.EditAsync(new EmailTemplateRequest.Edit
        {
            Id = id,
            Language = "nl",
            Subject = "Boeking {BookingNumber}",
            Body = "<p>Beste {GuestName}</p>"
        });

        var template = await LoadTemplateAsync();
        template.TranslationIn("nl").Subject.ShouldBe("Boeking {BookingNumber}");
        template.TranslationIn("fr").Subject.ShouldBe("[fr] Booking Confirmation – {BookingNumber}");
    }
}
