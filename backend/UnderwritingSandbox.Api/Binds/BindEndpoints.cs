using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Api.Binds;

internal static class BindEndpoints
{
    public static void MapBindEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/submissions/{submissionId:int}/quotes/{quoteId:int}/options/{optionId:int}/bind",
            async Task<IResult> (int submissionId, int quoteId, int optionId, RequestBindHandler handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(submissionId, quoteId, optionId, cancellationToken);
                return result switch
                {
                    RequestBindResult.Accepted accepted =>
                        Results.Accepted(StatusPath(accepted.Request.Id), ToResponse(accepted.Request)),
                    RequestBindResult.NotFound => Results.NotFound(new
                    {
                        message = "Quote opcija nije pronađena za ovaj submission i quote."
                    }),
                    RequestBindResult.PublishUnconfirmed unconfirmed => Results.Json(new
                    {
                        requestId = unconfirmed.Request.Id,
                        statusUrl = StatusPath(unconfirmed.Request.Id),
                        message = "Bind zahtjev je spremljen, ali RabbitMQ nije potvrdio objavu. Provjeri status zahtjeva."
                    }, statusCode: StatusCodes.Status503ServiceUnavailable),
                    _ => throw new InvalidOperationException("Unknown bind request result.")
                };
            });

        app.MapGet("/bind-requests/{requestId:int}", async Task<IResult> (
            int requestId, IBindRequestStore requests, CancellationToken cancellationToken) =>
        {
            var request = await requests.FindAsync(requestId, cancellationToken);
            return request is null ? Results.NotFound() : Results.Ok(ToResponse(request));
        });
    }

    private static string StatusPath(int requestId) => $"/bind-requests/{requestId}";

    private static object ToResponse(BindRequest request) => new
    {
        requestId = request.Id,
        request.QuoteOptionId,
        status = request.Status.ToString(),
        request.RequestedAt,
        request.CompletedAt,
        request.RejectionReasons
    };
}
