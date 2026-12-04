using Rise.Services.Email;

namespace Rise.Services.Tests.Email;

/// <summary>
/// tests for <see cref="EmailTranslationText"/>, the placeholders must survive the machine translation
/// </summary>
public class EmailTranslationTextShould
{
    [Fact]
    public void WrapThePlaceholdersOfTheBodyText()
    {
        var body = "<p>Dear {GuestName}, booking {BookingNumber}.</p>";

        EmailTranslationText.ProtectBody(body).ShouldBe(
            "<p>Dear <span class=\"notranslate\">{GuestName}</span>, booking <span class=\"notranslate\">{BookingNumber}</span>.</p>");
    }

    [Fact]
    public void LeaveThePlaceholdersInsideATagAsTheyAre()
    {
        var body = "<a href=\"{PaymentLink}\">Pay</a>";

        EmailTranslationText.ProtectBody(body).ShouldBe(body);
    }

    [Fact]
    public void EncodeTheSubjectAsHtml()
    {
        EmailTranslationText.ProtectSubject("Rooms & suites – {BookingNumber}")
            .ShouldBe("Rooms &amp; suites – <span class=\"notranslate\">{BookingNumber}</span>");
    }

    [Fact]
    public void RemoveTheSpansAndSetTheLanguageOfTheBody()
    {
        var translated = "<html lang=\"en\"><body><p>Beste <span class='notranslate'> {GuestName} </span>,</p></body></html>";

        EmailTranslationText.RestoreBody(translated, "nl")
            .ShouldBe("<html lang=\"nl\"><body><p>Beste {GuestName},</p></body></html>");
    }

    [Fact]
    public void DecodeTheSubject()
    {
        EmailTranslationText.RestoreSubject("Kamers &amp; suites – <span class=\"notranslate\">{BookingNumber}</span>")
            .ShouldBe("Kamers & suites – {BookingNumber}");
    }

    [Fact]
    public void ReportThePlaceholdersTheTranslationLost()
    {
        EmailTranslationText.MissingPlaceholders("{GuestName} {CheckIn} {CheckOut}", "{GuestName} {Inchecken} {CheckOut}")
            .ShouldBe(["{CheckIn}"]);
    }

    [Fact]
    public void RoundTripABodyUnchangedWhenNothingIsTranslated()
    {
        var body = "<!DOCTYPE html><html lang=\"en\"><head><style>p{color:red}</style></head><body><p>{GuestName}</p></body></html>";

        EmailTranslationText.RestoreBody(EmailTranslationText.ProtectBody(body), "en").ShouldBe(body);
    }
}
