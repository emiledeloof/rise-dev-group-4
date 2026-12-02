using Microsoft.Extensions.Options;
using Rise.Services.Reviews.Google;

namespace Rise.Server.Reviews;

/// <summary>
/// copies the Google reviews into the db when the server starts and then every GooglePlaces:SyncInterval
/// does nothing without GooglePlaces:PlaceId and GooglePlaces:ApiKey, eg in development or in the tests
/// </summary>
public class ReviewSyncWorker(IServiceScopeFactory scopeFactory, IOptions<GooglePlacesOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            Log.Information("Google review sync is off, set GooglePlaces:PlaceId and GooglePlaces:ApiKey to turn it on");
            return;
        }

        // * at least a minute, so a wrong setting can't make the server call Google in a loop
        var interval = settings.SyncInterval < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : settings.SyncInterval;
        using var timer = new PeriodicTimer(interval);

        do
        {
            await SyncOnceAsync(stoppingToken);
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task SyncOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // the db context is scoped, a background service lives for the whole app, so a new scope per sync
            await using var scope = scopeFactory.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IReviewSyncService>().SyncAsync(stoppingToken);

            if (!result.IsSuccess)
                Log.Warning("Google review sync failed, the previous reviews are kept: {Errors}", string.Join(", ", result.Errors));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the server stops
        }
        catch (Exception ex)
        {
            // ! never let the worker die, eg two servers adding the same new review at once, the next sync fixes it
            Log.Error(ex, "Google review sync crashed, the previous reviews are kept");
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
