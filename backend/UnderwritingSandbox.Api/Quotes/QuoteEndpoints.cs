using MongoDB.Driver;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Quotes.CreateQuote;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Quotes;

namespace UnderwritingSandbox.Api.Quotes;

internal static class QuoteEndpoints
{
    private sealed record CreateQuoteRequest(decimal? Premium, decimal? Limit, decimal? Deductible,
        bool IsRenewal = false, decimal? ExpiringPremium = null);

    private sealed record AddQuoteOptionRequest(decimal? Premium, decimal? Limit, decimal? Deductible);

    private sealed record OverrideRateChangeRequest(decimal? OverridePercent, string? Comment);

    public static void MapQuoteEndpoints(this IEndpointRouteBuilder app, string brokerCheckRegion)
    {
        app.MapGet("/submissions/{submissionId:int}/quotes", async Task<IResult> (
            int submissionId, MongoQuoteReadModel readModel, ILogger<MongoQuoteReadModel> logger,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var quotes = await readModel.ListForSubmissionAsync(submissionId, cancellationToken);
                return Results.Ok(quotes.Select(ToReadResponse).ToArray());
            }
            catch (Exception exception) when (
                !cancellationToken.IsCancellationRequested && exception is MongoException or TimeoutException)
            {
                logger.LogWarning(exception, "Could not read the quote list for submission {SubmissionId}.", submissionId);
                return Results.Problem("Lista quoteova trenutno nije dostupna.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        app.MapGet("/submissions/{submissionId:int}/quotes/{quoteId:int}", async Task<IResult> (
            int submissionId, int quoteId, IQuoteRepository quotes, CancellationToken cancellationToken) =>
        {
            var quote = await quotes.FindAsync(submissionId, quoteId, cancellationToken);
            return quote is null ? Results.NotFound() : Results.Ok(ToResponse(quote));
        });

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
                CreateQuoteResult.BlockedByControls blocked => QuoteControlsConflict(blocked.Report, "Quote nije kreiran"),
                CreateQuoteResult.Created created => Results.Json(ToResponse(created.Quote),
                    statusCode: StatusCodes.Status201Created),
                _ => throw new InvalidOperationException("Unknown quote creation result.")
            };
        });

        app.MapPost("/submissions/{submissionId:int}/quotes/{quoteId:int}/options", async Task<IResult> (
            int submissionId, int quoteId, AddQuoteOptionRequest request,
            AddQuoteOptionHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(submissionId, quoteId,
                request.Premium, request.Limit, request.Deductible, brokerCheckRegion, cancellationToken);

            return result switch
            {
                AddQuoteOptionResult.Added added => Results.Json(ToOptionResponse(added.Option),
                    statusCode: StatusCodes.Status201Created),
                AddQuoteOptionResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
                AddQuoteOptionResult.NotFound => Results.NotFound(new { message = "Quote nije pronađen za ovaj submission." }),
                AddQuoteOptionResult.BlockedByControls blocked => QuoteControlsConflict(blocked.Report, "Opcija nije dodana"),
                _ => throw new InvalidOperationException("Unknown quote option result.")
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

    private static IResult QuoteControlsConflict(ControlsReport report, string action)
    {
        var lineSizeFailure = report.Checks.FirstOrDefault(check =>
            check.Code == MaximumLineSizeRule.RuleCode && check.Result.Status == ControlStatus.Failed);
        var message = lineSizeFailure is null
            ? $"{action} jer kontrole za Quote imaju rezultat Failed. Osvježi detalje i pregledaj kontrole."
            : $"{action}. {lineSizeFailure.Result.Message}";

        return Results.Conflict(new { message });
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
        options = quote.Options.OrderBy(option => option.Id).Select(ToOptionResponse).ToArray()
    };

    private static object ToOptionResponse(QuoteOption option) =>
        new { option.Id, option.Premium, option.Limit, option.Deductible };

    private static object ToReadResponse(QuoteReadDocument quote) => new
    {
        id = quote.Id,
        submissionId = quote.SubmissionId,
        brokerId = quote.BrokerId,
        brokerName = quote.BrokerName,
        insuredName = quote.InsuredName,
        technicalPrice = quote.TechnicalPrice,
        benchmarkPrice = quote.BenchmarkPrice,
        isRenewal = quote.IsRenewal,
        expiringPremium = quote.ExpiringPremium,
        rateChangePercent = quote.RateChangePercent,
        rateChangeOverridePercent = quote.RateChangeOverridePercent,
        rateChangeOverrideComment = quote.RateChangeOverrideComment,
        effectiveRateChangePercent = quote.RateChangeOverridePercent ?? quote.RateChangePercent,
        options = quote.Options.Select(option => new { id = option.OptionId, option.Premium, option.Limit, option.Deductible }).ToArray()
    };
}
