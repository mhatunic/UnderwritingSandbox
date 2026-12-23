using System.Diagnostics;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Api.Binds;

internal static class BindEndpoints
{
    public static void MapBindEndpoints(this IEndpointRouteBuilder app)
    {
        const string optionBindPath = "/submissions/{submissionId:int}/quotes/{quoteId:int}/options/{optionId:int}/bind";

        app.MapGet(optionBindPath, async Task<IResult> (int submissionId, int quoteId, int optionId,
            IQuoteRepository quotes, IBindRequestStore requests, CancellationToken cancellationToken) =>
        {
            var quote = await quotes.FindAsync(submissionId, quoteId, cancellationToken);
            if (quote is null || !quote.Options.Any(option => option.Id == optionId))
                return Results.NotFound();

            var request = await requests.FindLatestForOptionAsync(optionId, cancellationToken);
            return Results.Ok(new { request = request is null ? null : ToResponse(request) });
        });

        app.MapPost(optionBindPath,
            async Task<IResult> (int submissionId, int quoteId, int optionId, RequestBindHandler handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(submissionId, quoteId, optionId, cancellationToken);
                return result switch
                {
                    RequestBindResult.Accepted accepted => ToAcceptedResponse(accepted.Request),
                    RequestBindResult.NotFound => Results.NotFound(new
                    {
                        message = "Quote opcija nije pronađena za ovaj submission i quote."
                    }),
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

    private static IResult ToAcceptedResponse(BindRequest request)
    {
        Activity.Current?.SetTag("underwriting.bind.request_id", request.Id);
        return Results.Accepted(StatusPath(request.Id), ToResponse(request));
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
