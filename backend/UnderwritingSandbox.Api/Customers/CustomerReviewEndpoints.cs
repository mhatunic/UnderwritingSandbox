using UnderwritingSandbox.Application.Insureds;

namespace UnderwritingSandbox.Api.Customers;

internal static class CustomerReviewEndpoints
{
    public static void MapCustomerReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/customers/review", async (ICustomerReviewQuery query, CancellationToken cancellationToken) =>
            Results.Ok(await query.GetAsync(cancellationToken)));
    }
}
