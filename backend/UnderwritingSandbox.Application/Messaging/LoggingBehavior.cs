using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace UnderwritingSandbox.Application.Messaging;

public sealed class LoggingBehavior<TRequest, TResult>(ILogger<LoggingBehavior<TRequest, TResult>> logger)
    : IPipelineBehavior<TRequest, TResult>
{
    public async Task<TResult> HandleAsync(TRequest request, RequestContinuation<TResult> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var startedAt = Stopwatch.GetTimestamp();
        logger.LogInformation("Handling {RequestName}.", requestName);

        try
        {
            var result = await next();
            logger.LogInformation("Handled {RequestName} with {ResultType} in {ElapsedMs} ms.",
                requestName, result is null ? null : result.GetType().Name,
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return result;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Handling {RequestName} failed after {ElapsedMs} ms.",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }
    }
}
