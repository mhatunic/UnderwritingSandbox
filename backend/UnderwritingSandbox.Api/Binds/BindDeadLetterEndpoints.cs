using RabbitMQ.Client.Exceptions;
using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Binds;

internal static class BindDeadLetterEndpoints
{
    public static void MapBindDeadLetterEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/dev/bind-requests/dlq/replay", async Task<IResult> (
            BindDeadLetterReplay replay, ILogger<BindDeadLetterReplay> logger, CancellationToken cancellationToken) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(10));

            try
            {
                var result = await replay.ReplayNextAsync(deadline.Token);
                return result switch
                {
                    BindDeadLetterReplayResult.Empty => Results.NoContent(),
                    BindDeadLetterReplayResult.NoReplayableMessage => Results.Conflict(new
                    {
                        message = "DLQ sadrži poruke bez ispravnog Bind sadržaja ili MessageId-ja. Provjeri ih u RabbitMQ-u."
                    }),
                    BindDeadLetterReplayResult.Replayed sent => Results.Accepted($"/bind-requests/{sent.BindRequestId}",
                        new { requestId = sent.BindRequestId, sent.MessageId }),
                    _ => throw new InvalidOperationException("Unknown Bind DLQ replay result.")
                };
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
                exception is RabbitMQClientException or IOException or TimeoutException or OperationCanceledException)
            {
                logger.LogWarning(exception, "Bind DLQ replay could not complete.");
                return Results.Problem("Ponovno slanje iz DLQ-a nije potvrđeno. Provjeri RabbitMQ i status Bind zahtjeva.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
    }
}
