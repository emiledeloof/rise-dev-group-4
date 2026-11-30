using Rise.Domain.Contact;

namespace Rise.Domain.Tests.Contact;

/// <summary>
/// Unit tests for <see cref="ContactRequest"/>.
/// </summary>
public class ContactRequestShould
{
    [Fact]
    public void TrimValuesAndNormalizeBlankPhoneNumber()
    {
        var request = new ContactRequest(
            "  Jan Janssens  ",
            "  jan@example.com  ",
            "  Availability in July  ",
            "  Hello, do you have a room available?  ",
            "   ");

        request.Name.ShouldBe("Jan Janssens");
        request.Email.ShouldBe("jan@example.com");
        request.Subject.ShouldBe("Availability in July");
        request.Message.ShouldBe("Hello, do you have a room available?");
        request.PhoneNumber.ShouldBeNull();
    }

    [Fact]
    public void KeepTrimmedPhoneNumberWhenProvided()
    {
        var request = new ContactRequest(
            "Jan Janssens",
            "jan@example.com",
            "Question",
            "Message body",
            "  +32 470 12 34 56  ");

        request.PhoneNumber.ShouldBe("+32 470 12 34 56");
    }

    [Theory]
    [InlineData("", "jan@example.com", "Subject", "Message")]
    [InlineData("   ", "jan@example.com", "Subject", "Message")]
    [InlineData("Jan", "", "Subject", "Message")]
    [InlineData("Jan", "   ", "Subject", "Message")]
    [InlineData("Jan", "jan@example.com", "", "Message")]
    [InlineData("Jan", "jan@example.com", "   ", "Message")]
    [InlineData("Jan", "jan@example.com", "Subject", "")]
    [InlineData("Jan", "jan@example.com", "Subject", "   ")]
    public void RefuseMissingRequiredFields(string name, string email, string subject, string message)
    {
        Action act = () => new ContactRequest(name, email, subject, message);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("@example.com")]
    [InlineData("jan@")]
    [InlineData("jan @example.com")]
    public void RefuseInvalidEmailAddress(string email)
    {
        Action act = () => new ContactRequest("Jan", email, "Subject", "Message");

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseValuesExceedingMaxLengths()
    {
        Should.Throw<ArgumentException>(() => new ContactRequest(
            new string('a', ContactRequest.MaxNameLength + 1),
            "jan@example.com",
            "Subject",
            "Message"));

        Should.Throw<ArgumentException>(() => new ContactRequest(
            "Jan",
            new string('a', ContactRequest.MaxEmailLength - 10) + "@example.com",
            "Subject",
            "Message"));

        Should.Throw<ArgumentException>(() => new ContactRequest(
            "Jan",
            "jan@example.com",
            new string('a', ContactRequest.MaxSubjectLength + 1),
            "Message"));

        Should.Throw<ArgumentException>(() => new ContactRequest(
            "Jan",
            "jan@example.com",
            "Subject",
            new string('a', ContactRequest.MaxMessageLength + 1)));

        Should.Throw<ArgumentException>(() => new ContactRequest(
            "Jan",
            "jan@example.com",
            "Subject",
            "Message",
            new string('1', ContactRequest.MaxPhoneLength + 1)));
    }

    [Fact]
    public void StartUnreadAndKeepFirstReadTimestampWhenMarkedAsRead()
    {
        var request = new ContactRequest("Jan", "jan@example.com", "Subject", "Message");
        var firstRead = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        var laterRead = new DateTime(2026, 11, 30, 14, 0, 0, DateTimeKind.Utc);

        request.ReadAt.ShouldBeNull();

        request.MarkAsRead(firstRead);
        request.ReadAt.ShouldBe(firstRead);

        request.MarkAsRead(laterRead);
        request.ReadAt.ShouldBe(firstRead);
    }
}

