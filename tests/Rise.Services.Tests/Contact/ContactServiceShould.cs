using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Rise.Services.Contact;
using Rise.Services.Email;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Contact;

namespace Rise.Services.Tests.Contact;

/// <summary>
/// Unit tests for <see cref="ContactService"/>.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class ContactServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SaveRequestAndSkipNotificationWhenAdminEmailIsNotConfigured()
    {
        await using var dbContext = database.CreateDbContext();
        var emailSender = Substitute.For<IEmailSender>();
        var service = new ContactService(dbContext, emailSender, Options.Create(new EmailOptions()));

        var result = await service.SubmitAsync(new ContactFormRequest.Create
        {
            Name = "Marie & <Luc>",
            Email = "marie@example.com",
            PhoneNumber = "+33 6 12 34 56 78",
            Subject = "Summer booking\r\ninquiry",
            Message = "Hello <host>,\nIs July free?"
        });

        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.Id.ShouldBeGreaterThan(0);

        await using var assertContext = database.CreateDbContext();
        var saved = await assertContext.ContactRequests.SingleAsync();
        saved.Name.ShouldBe("Marie & <Luc>");
        saved.Email.ShouldBe("marie@example.com");
        saved.PhoneNumber.ShouldBe("+33 6 12 34 56 78");

        await emailSender.DidNotReceiveWithAnyArgs().SendAsync(
            default!,
            default!,
            default!,
            default!,
            default);
    }

    [Fact]
    public async Task UseConfiguredAdminNotificationEmailWhenProvided()
    {
        await using var dbContext = database.CreateDbContext();
        var emailSender = Substitute.For<IEmailSender>();
        var options = Options.Create(new EmailOptions { AdminNotificationEmail = "  owner@custom.example.com  " });
        var service = new ContactService(dbContext, emailSender, options);

        var result = await service.SubmitAsync(new ContactFormRequest.Create
        {
            Name = "Marie & <Luc>",
            Email = "marie@example.com",
            Subject = "Summer booking\r\ninquiry",
            Message = "Hello <host>,\nIs July free?"
        });

        result.Status.ShouldBe(ResultStatus.Created);

        await emailSender.Received(1).SendAsync(
            "owner@custom.example.com",
            "Stazzu La Vigna di Maria",
            "New contact request: Summer booking  inquiry",
            Arg.Is<string>(body =>
                body.Contains("Marie &amp; &lt;Luc&gt;") &&
                body.Contains("Hello &lt;host&gt;,<br />Is July free?")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SucceedAndPersistRequestWhenEmailSendingFails()
    {
        await using var dbContext = database.CreateDbContext();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender
            .SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable"));
        var options = Options.Create(new EmailOptions { AdminNotificationEmail = "owner@example.com" });
        var service = new ContactService(dbContext, emailSender, options);

        var result = await service.SubmitAsync(new ContactFormRequest.Create
        {
            Name = "Lukas",
            Email = "lukas@example.com",
            Subject = "Parking",
            Message = "Is parking available on site?"
        });

        result.Status.ShouldBe(ResultStatus.Created);
        await using var assertContext = database.CreateDbContext();
        (await assertContext.ContactRequests.CountAsync()).ShouldBe(1);
    }
}
