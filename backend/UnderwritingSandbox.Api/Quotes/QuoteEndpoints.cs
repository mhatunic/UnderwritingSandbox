using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Quotes.CreateQuote;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Api.Quotes;

internal static class QuoteEndpoints
{
    private sealed record CreateQuoteRequest(decimal? Premium, decimal? Limit, decimal? Deductible,
        bool IsRenewal = false, decimal? ExpiringPremium = null);

    private sealed record OverrideRateChangeRequest(decimal? OverridePercent, string? Comment);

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
                CreateQuoteResult.Created created => Results.Json(ToResponse(created.Quote),
                    statusCode: StatusCodes.Status201Created),
                _ => throw new InvalidOperationException("Unknown quote creation result.")
            };
        });

        app.MapPut("/submissions/{submissionId:int}/quotes/{quoteId:int}/rate-change-override", async Task<IResult> (
            int submissionId, int quoteId, OverrideRateChangeRequest request,
            OverrideQuoteRateChangeHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(
                submissionId, quoteId, request.OverridePercent, request.Comment, cancellationToken);

            return result switch
            {
                OverrideQuoteRateChangeResult.Saved saved => Results.Ok(ToResponse(saved.Quote)),
                OverrideQuoteRateChangeResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
                OverrideQuoteRateChangeResult.NotFound => Results.NotFound(new { message = "Quote nije pronađen za ovaj submission." }),
                OverrideQuoteRateChangeResult.NotApplicable =>
                    Results.Conflict(new { message = "Override je dostupan za renewal s izračunatim rate changeom." }),
                OverrideQuoteRateChangeResult.Conflict =>
                    Results.Conflict(new { message = "Rate change je u međuvremenu promijenjen. Provjeri spremljenu vrijednost prije nove izmjene." }),
                _ => throw new InvalidOperationException("Unknown rate change override result.")
            };
        });
    }

    private static object ToResponse(Quote quote) => new
    {
        id = quote.Id,
        submissionId = quote.SubmissionId,
        technicalPrice = quote.TechnicalPrice,
        benchmarkPrice = quote.BenchmarkPrice,
        isRenewal = quote.IsRenewal,
        expiringPremium = quote.ExpiringPremium,
        rateChangePercent = quote.RateChangePercent,
        rateChangeOverridePercent = quote.RateChangeOverridePercent,
        rateChangeOverrideComment = quote.RateChangeOverrideComment,
        effectiveRateChangePercent = quote.EffectiveRateChangePercent,
        options = quote.Options.Select(option => new { option.Id, option.Premium, option.Limit, option.Deductible }).ToArray()
    };
}
