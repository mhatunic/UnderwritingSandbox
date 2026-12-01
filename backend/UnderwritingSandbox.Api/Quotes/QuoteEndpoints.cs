using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Quotes.CreateQuote;

namespace UnderwritingSandbox.Api.Quotes;

internal static class QuoteEndpoints
{
    private sealed record CreateQuoteRequest(decimal? Premium, decimal? Limit, decimal? Deductible,
        bool IsRenewal = false, decimal? ExpiringPremium = null);

    public static void MapQuoteEndpoints(this IEndpointRouteBuilder app, string brokerCheckRegion)
    {
        app.MapPost("/submissions/{submissionId:int}/quotes", async Task<IResult> (
            int submissionId, CreateQuoteRequest request,
            Mediator<CreateQuoteCommand, CreateQuoteResult> mediator, CancellationToken cancellationToken) =>
        {
            var result = await mediator.SendAsync(
                new CreateQuoteCommand(submissionId, request.Premium, request.Limit, request.Deductible,
                    brokerCheckRegion, request.IsRenewal, request.ExpiringPremium),
                cancellationToken);

            return result switch
            {
                CreateQuoteResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
                CreateQuoteResult.SubmissionNotFound => Results.NotFound(new { message = "Submission nije pronađen." }),
                CreateQuoteResult.BlockedByControls => Results.Conflict(new
                {
                    message = "Quote nije kreiran jer kontrole za Quote imaju rezultat Failed. Osvježi detalje i pregledaj kontrole."
                }),
                CreateQuoteResult.Created created => Results.Json(new
                {
                    id = created.Quote.Id,
                    submissionId = created.Quote.SubmissionId,
                    isRenewal = created.Quote.IsRenewal,
                    expiringPremium = created.Quote.ExpiringPremium,
                    rateChangePercent = created.Quote.RateChangePercent,
                    options = created.Quote.Options.Select(option => new
                    {
                        id = option.Id,
                        premium = option.Premium,
                        limit = option.Limit,
                        deductible = option.Deductible
                    }).ToArray()
                }, statusCode: StatusCodes.Status201Created),
                _ => throw new InvalidOperationException("Unknown quote creation result.")
            };
        });
    }
}
