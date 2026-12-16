using UnderwritingSandbox.Application.Audit;

namespace UnderwritingSandbox.Api.Audit;

internal static class AuditEndpoints
{
    public static void MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/submissions/{submissionId:int:min(1)}/audit", async Task<IResult> (
            int submissionId, IAuditTrailQuery query, CancellationToken cancellationToken) =>
        {
            var entries = await query.GetForSubmissionAsync(submissionId, cancellationToken);
            return entries is null ? Results.NotFound() : Results.Ok(entries);
        });
    }
}
