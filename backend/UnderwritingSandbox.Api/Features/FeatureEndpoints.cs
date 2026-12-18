using Microsoft.Extensions.Options;

namespace UnderwritingSandbox.Api.Features;

internal static class FeatureEndpoints
{
    public static void MapFeatureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/features", (HttpContext context, IOptions<FeatureOptions> features) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { portfolioDashboardEnabled = features.Value.PortfolioDashboardEnabled });
        });
    }
}
