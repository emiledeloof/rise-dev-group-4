using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Services.Email;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Email;

/// <summary>
/// placeholder values of the review e-mail, see <see cref="ReviewRequestEmailContent"/>
/// </summary>
public class ReviewRequestEmailContentShould
{
    private const string Url = "https://rise.example.com/booking/details/0123";

    private static Booking Booking(string language = "en", string name = "Marie Dubois")
        => new("20261101-SVM-000001",
            new Guest(name, "marie@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            new DateOnly(2026, 7, 15), new DateOnly(2026, 7, 20), 2, language: language);

    private static string Link(Booking booking, string url = Url)
        => ReviewRequestEmailContent.BodyValues(booking, url)[ReviewRequestPlaceholders.ReviewLink];

    [Fact]
    public void LinkToTheBookingPage()
        => Link(Booking()).ShouldContain($"<a href='{Url}'");

    [Fact]
    public void EncodeTheLink()
        => Link(Booking(), "https://rise.example.com/'><script>").ShouldNotContain("<script>");

    [Theory]
    [InlineData("en", "Write your review", "20 July 2026")]
    [InlineData("nl", "Schrijf uw beoordeling", "20 juli 2026")]
    [InlineData("fr", "Rédiger votre avis", "20 juillet 2026")]
    [InlineData("de", "Bewertung schreiben", "20 Juli 2026")]
    [InlineData("it", "Scriva la sua recensione", "20 luglio 2026")]
    [InlineData("pl", "Napisz recenzję", "20 lipca 2026")]
    public void WriteTheButtonAndTheDatesInTheLanguageOfTheBooking(string language, string button, string checkOut)
    {
        var booking = Booking(language);

        Link(booking).ShouldContain(System.Net.WebUtility.HtmlEncode(button));
        ReviewRequestEmailContent.SubjectValues(booking)[ReviewRequestPlaceholders.CheckOut].ShouldBe(checkOut);
    }

    [Fact]
    public void EncodeTheNameInTheBodyButNotInTheSubject()
    {
        var booking = Booking(name: "Jan <b>Janssens</b>");

        ReviewRequestEmailContent.BodyValues(booking, Url)[ReviewRequestPlaceholders.GuestName].ShouldBe("Jan &lt;b&gt;Janssens&lt;/b&gt;");
        ReviewRequestEmailContent.SubjectValues(booking)[ReviewRequestPlaceholders.GuestName].ShouldBe("Jan <b>Janssens</b>");
    }
}
