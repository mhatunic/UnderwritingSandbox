using UnderwritingSandbox.Application.Binds;

namespace UnderwritingSandbox.Api.Binds;

internal sealed class BindTimeoutWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
    ILogger<BindTimeoutWorker> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval, timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IBindRequestStore>();
                var rejected = await store.RejectExpiredAsync(stoppingToken);
                if (rejected > 0)
                    logger.LogInformation("Rejected {Count} expired Bind requests.", rejected);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not expire Bind requests. The worker will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
