using UnderwritingSandbox.Api.Pagination;
using UnderwritingSandbox.Application.Policies;

namespace UnderwritingSandbox.Api.Policies;

internal static class PolicyEndpoints
{
    public static void MapPolicyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policies", (int? page, int? pageSize, IIssuedPolicyQuery query,
            CancellationToken cancellationToken) =>
            ListPagination.GetAsync(page, pageSize,
                () => query.GetAsync(cancellationToken),
                request => query.GetPageAsync(request, cancellationToken)));
    }
}
