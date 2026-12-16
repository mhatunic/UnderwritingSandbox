using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Events;

internal sealed class UnderwritingOutboxDispatcher(IServiceScopeFactory scopeFactory,
    ILogger<UnderwritingOutboxDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan PollDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dispatch = scope.ServiceProvider.GetRequiredService<UnderwritingOutboxDispatch>();
                if (await dispatch.TryDispatchNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Underwriting outbox dispatch failed. The dispatcher will retry.");
            }

            await Task.Delay(PollDelay, stoppingToken);
        }
    }
}
