using MongoDB.Driver;
using Npgsql;
using UnderwritingSandbox.Infrastructure.Quotes;

namespace UnderwritingSandbox.Api.Quotes;

internal sealed class QuoteProjectionWorker(QuoteProjectionQueue queue, IServiceScopeFactory scopeFactory,
    MongoQuoteReadModel readModel, ILogger<QuoteProjectionWorker> logger) : BackgroundService
{
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RetryAsync(() => BackfillAsync(stoppingToken), "startup backfill", stoppingToken);

        await foreach (var (quoteId, submissionId) in queue.ReadAllAsync(stoppingToken))
        {
            await RetryAsync(async () =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var source = scope.ServiceProvider.GetRequiredService<EfQuoteProjectionSource>();
                var document = await source.FindAsync(quoteId, submissionId, stoppingToken);
                if (document is not null)
                    await readModel.UpsertAsync(document, stoppingToken);
            }, $"quote {quoteId}", stoppingToken);
        }
    }

    private async Task BackfillAsync(CancellationToken cancellationToken)
    {
        await readModel.EnsureIndexAsync(cancellationToken);
        var afterId = 0;
        while (true)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var source = scope.ServiceProvider.GetRequiredService<EfQuoteProjectionSource>();
            var batch = await source.ReadBatchAsync(afterId, BatchSize, cancellationToken);
            if (batch.Count == 0)
                return;

            foreach (var document in batch)
                await readModel.UpsertAsync(document, cancellationToken);

            afterId = batch.Max(document => document.Id);
        }
    }

    private async Task RetryAsync(Func<Task> operation, string work, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await operation();
                return;
            }
            catch (Exception exception) when (
                !cancellationToken.IsCancellationRequested && exception is MongoException or NpgsqlException or TimeoutException)
            {
                logger.LogWarning(exception, "Quote projection could not process {Work}. Retrying.", work);
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }
}
