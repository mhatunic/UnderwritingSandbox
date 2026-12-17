using UnderwritingSandbox.Application.Policies;

namespace UnderwritingSandbox.Api.Policies;

internal static class PolicyEndpoints
{
    public static void MapPolicyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policies", async (IIssuedPolicyQuery query, CancellationToken cancellationToken) =>
            Results.Ok(await query.GetAsync(cancellationToken)));
    }
}
