using Destructurama;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.PromotionCodes;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Shouldly;

namespace Rise.Services.Tests.Guests;

/// <summary>
/// GlobalRequestLogger writes every request body at debug level, the personal data of a guest must not end up in the logs (GDPR)
/// </summary>
public class PersonalDataLoggingShould
{
    private sealed class Capture : ILogEventSink
    {
        public List<string> Lines { get; } = [];
        public void Emit(LogEvent logEvent) => Lines.Add(logEvent.RenderMessage());
    }

    // same setup as Server/Program.cs, returns what the request logger would write
    private static string Logged(object request)
    {
        var capture = new Capture();
        using var logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Destructure.UsingAttributes()
            .WriteTo.Sink(capture)
            .CreateLogger();

        logger.Debug("Requesting {@RequestParameters}", request);
        return capture.Lines.ShouldHaveSingleItem();
    }

    private static GuestRequest.Create Marie() => new()
    {
        FirstName = "Marie",
        LastName = "Dubois",
        Email = "marie@example.com",
        PhoneNumber = "+33 6 12 34 56 78",
        AddressLine1 = "12 rue des Lilas",
        AddressLine2 = "Bat. B",
        Country = "France",
    };

    private static void ShouldHideMarie(string line)
    {
        line.ShouldNotContain("Marie");
        line.ShouldNotContain("Dubois");
        line.ShouldNotContain("marie@example.com");
        line.ShouldNotContain("+33 6 12 34 56 78");
        line.ShouldNotContain("rue des Lilas");
        line.ShouldNotContain("Bat. B");
    }

    [Fact]
    public void MaskTheGuestOfANewGuest()
    {
        var line = Logged(Marie());

        ShouldHideMarie(line);
        // the country alone says nothing about who it is, it helps to read the logs
        line.ShouldContain("France");
    }

    [Fact]
    public void MaskTheGuestAndTheRemarksOfABooking()
    {
        var line = Logged(new BookingRequest.Create
        {
            CheckIn = new DateOnly(2026, 12, 1),
            CheckOut = new DateOnly(2026, 12, 3),
            Guest = Marie(),
            Remarks = "Allergic to nuts",
        });

        ShouldHideMarie(line);
        line.ShouldNotContain("Allergic");
    }

    [Fact]
    public void MaskTheEmailOfAPromotionCodeCheck()
    {
        var line = Logged(new PromotionCodeRequest.Validate { Code = "SUMMER10", GuestEmail = "marie@example.com" });

        line.ShouldContain("SUMMER10");
        line.ShouldNotContain("marie@example.com");
    }

    [Fact]
    public void MaskTheEmailAPromotionCodeIsKeptFor()
    {
        var line = Logged(new PromotionCodeRequest.Edit { Code = "MARIE10", EmailRestriction = "marie@example.com" });

        line.ShouldNotContain("marie@example.com");
    }
}
