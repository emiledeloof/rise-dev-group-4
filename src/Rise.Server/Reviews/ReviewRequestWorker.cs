using Microsoft.Extensions.Options;
using Rise.Services.Reviews;
using Rise.Shared.Common;

namespace Rise.Server.Reviews;

/// <summary>
/// the daily job of the review e-mail: every ReviewRequests:CheckInterval it sends the e-mails that are due,
/// from ReviewRequests:SendFromHour on (estate time). Each check only sends what wasn't sent yet,
/// so checking more than once a day, a restart or the servers running it side by side never send an e-mail twice.
/// off with ReviewRequests:Enabled = false
/// </summary>
public class ReviewRequestWorker(IServiceScopeFactory scopeFactory, IOptions<ReviewRequestOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            Log.Information("Review e-mails are off, set ReviewRequests:Enabled to true to turn them on");
            return;
        }

        // * at least a minute, so a wrong setting can't make the server query the bookings in a loop
        var interval = settings.CheckInterval < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : settings.CheckInterval;
        using var timer = new PeriodicTimer(interval);

        do
        {
            if (EstateClock.Now().Hour >= settings.SendFromHour)
                await SendOnceAsync(stoppingToken);
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task SendOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // the db context is scoped, a background service lives for the whole app, so a new scope per run
            await using var scope = scopeFactory.CreateAsyncScope();
            var sent = await scope.ServiceProvider.GetRequiredService<IReviewRequestService>()
                .SendDueAsync(EstateClock.Today(), stoppingToken);

            if (sent > 0)
                Log.Information("{Count} review e-mails sent", sent);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the server stops
        }
        catch (Exception ex)
        {
            // ! never let the worker die, the next check sends what is still due
            Log.Error(ex, "Sending the review e-mails crashed, the next check tries again");
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
