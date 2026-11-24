using UnderwritingSandbox.Application.Insureds;

namespace UnderwritingSandbox.Api.Customers;

internal static class CustomerReviewEndpoints
{
    public static void MapCustomerReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/customers/review", async (ICustomerReviewQuery query, CancellationToken cancellationToken) =>
            Results.Ok(await query.GetAsync(cancellationToken)));

        app.MapPost("/api/customers/{insuredId:int}/verify", async Task<IResult> (
            int insuredId, ICustomerVerificationStore store, CancellationToken cancellationToken) =>
        {
            var result = await store.VerifyAsync(insuredId, cancellationToken);
            return result switch
            {
                CustomerVerificationResult.Verified => Results.NoContent(),
                CustomerVerificationResult.NotFound => Results.NotFound(),
                CustomerVerificationResult.NotPending => Results.Problem(
                    detail: "Samo klijenta koji čeka provjeru možeš označiti kao provjerenog.",
                    statusCode: StatusCodes.Status409Conflict),
                _ => throw new InvalidOperationException("Unknown customer verification result.")
            };
        });
    }
}
