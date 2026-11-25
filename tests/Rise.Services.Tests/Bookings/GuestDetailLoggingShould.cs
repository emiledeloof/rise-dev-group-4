using Destructurama;
using Rise.Shared.Bookings;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Shouldly;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// GlobalRequestLogger writes every request body at debug level, the guest token and email must not end up in the logs
/// </summary>
public class GuestDetailLoggingShould
{
    private sealed class Capture : ILogEventSink
    {
        public List<string> Lines { get; } = [];
        public void Emit(LogEvent logEvent) => Lines.Add(logEvent.RenderMessage());
    }

    [Fact]
    public void MaskTheTokenAndTheEmail()
    {
        // same setup as Server/Program.cs
        var capture = new Capture();
        using var logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Destructure.UsingAttributes()
            .WriteTo.Sink(capture)
            .CreateLogger();

        logger.Debug("Requesting {@RequestParameters}", new BookingRequest.GuestDetail
        {
            Token = "0123456789abcdef0123456789abcdef",
            Email = "marie@example.com",
        });

        var line = capture.Lines.ShouldHaveSingleItem();
        line.ShouldContain("GuestDetail");
        line.ShouldNotContain("0123456789abcdef");
        line.ShouldNotContain("marie@example.com");
    }

    [Fact]
    public void MaskTheTokenAndTheEmailOfACancellation()
    {
        // GuestCancel inherits Token and Email, the attributes must come along
        var capture = new Capture();
        using var logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Destructure.UsingAttributes()
            .WriteTo.Sink(capture)
            .CreateLogger();

        logger.Debug("Requesting {@RequestParameters}", new BookingRequest.GuestCancel
        {
            Token = "0123456789abcdef0123456789abcdef",
            Email = "marie@example.com",
            BookingRoomIds = [7],
        });

        var line = capture.Lines.ShouldHaveSingleItem();
        line.ShouldContain("GuestCancel");
        line.ShouldNotContain("0123456789abcdef");
        line.ShouldNotContain("marie@example.com");
    }
}
