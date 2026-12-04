using Rise.Services.Payments;

namespace Rise.Server.Payments;

/// <summary>
/// Every minute, ends the e-mailed payment links that ran out, see <see cref="PaymentLinkExpiryService"/>.
/// A link is valid 15 minutes, so a room is free again at most a minute late.
/// </summary>
public class PaymentLinkExpiryWorker(IServiceScopeFactory scopeFactory) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            await ExpireOnceAsync(stoppingToken);
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task ExpireOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // the db context is scoped, a background service lives for the whole app, so a new scope per run
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PaymentLinkExpiryService>().ExpireDueLinksAsync(DateTime.UtcNow, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the server stops
        }
        catch (Exception ex)
        {
            // ! never let the worker die, eg the database restarting, the next run tries again
            Log.Error(ex, "Expiring the payment links failed, they are tried again in a minute");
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
