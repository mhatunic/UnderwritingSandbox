using MongoDB.Driver;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.Api.Portfolio;

internal static class PortfolioEndpoints
{
    public static void MapPortfolioEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/portfolio/limits", async Task<IResult> (
            HttpContext context, CachedPortfolioTotals portfolio, ILogger<CachedPortfolioTotals> logger,
            CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            try
            {
                return Results.Ok(await portfolio.ListAsync(cancellationToken));
            }
            catch (Exception exception) when (
                !cancellationToken.IsCancellationRequested && exception is MongoException or TimeoutException)
            {
                logger.LogWarning(exception, "Could not read portfolio limits from MongoDB.");
                return Results.Problem("Portfolio limiti trenutno nisu dostupni.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
    }
}
