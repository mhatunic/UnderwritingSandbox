using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using UnderwritingSandbox.Application.Portfolio;

namespace UnderwritingSandbox.Infrastructure.Portfolio;

public sealed class CachedPortfolioTotals(MongoPortfolioReadModel portfolio, IDistributedCache cache,
    ILogger<CachedPortfolioTotals> logger)
{
    private const string CacheKey = "portfolio:limits:v1";
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(60);

    public async Task<IReadOnlyList<PortfolioLimitTotal>> ListAsync(CancellationToken cancellationToken)
    {
        try
        {
            var entry = await cache.GetAsync(CacheKey, cancellationToken);
            if (entry is not null &&
                JsonSerializer.Deserialize<PortfolioLimitTotal[]>(entry, JsonSerializerOptions.Web) is { } cached)
                return cached;
        }
        catch (Exception exception) when (
            !cancellationToken.IsCancellationRequested && exception is RedisException or TimeoutException)
        {
            logger.LogWarning(exception, "Portfolio cache is unavailable. Reading totals from MongoDB.");
            return await portfolio.ListTotalsAsync(cancellationToken);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Portfolio cache entry could not be read. Rebuilding it from MongoDB.");
        }

        var totals = await portfolio.ListTotalsAsync(cancellationToken);

        try
        {
            await cache.SetAsync(CacheKey, JsonSerializer.SerializeToUtf8Bytes(totals, JsonSerializerOptions.Web),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheLifetime }, cancellationToken);
        }
        catch (Exception exception) when (
            !cancellationToken.IsCancellationRequested && exception is RedisException or TimeoutException)
        {
            logger.LogWarning(exception, "Portfolio totals were read but could not be cached.");
        }

        return totals;
    }
}
