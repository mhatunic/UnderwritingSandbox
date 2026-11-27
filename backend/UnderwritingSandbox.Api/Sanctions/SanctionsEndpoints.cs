using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Api.Sanctions;

internal static class SanctionsEndpoints
{
    private sealed record ResolveHitRequest(string? PartyKind, int PartyId, string? EntryId, string? Reason);

    public static void MapSanctionsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/submissions/{id:int}/sanctions");

        group.MapGet("/hits", async Task<IResult> (int id, ISubmissionRepository submissions,
            SanctionsScreening screening, CancellationToken cancellationToken) =>
        {
            var submission = await submissions.FindAsync(id);
            return submission is null ? Results.NotFound() :
                Results.Ok(await screening.GetHitsAsync(submission, cancellationToken));
        });

        group.MapPost("/false-positives", async Task<IResult> (int id, ResolveHitRequest request,
            ISubmissionRepository submissions, SanctionsScreening screening, CancellationToken cancellationToken) =>
        {
            var reason = request.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > SanctionsFalsePositive.MaxReasonLength)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["reason"] = [$"Unesi razlog do {SanctionsFalsePositive.MaxReasonLength} znakova."]
                });

            if (request.PartyKind is not ("Insured" or "AdditionalParty") || request.PartyId <= 0 ||
                string.IsNullOrWhiteSpace(request.EntryId))
                return Results.BadRequest(new { message = "Identifikator sanctions podudaranja nije ispravan." });

            var submission = await submissions.FindAsync(id);
            if (submission is null) return Results.NotFound();

            var resolved = await screening.ResolveFalsePositiveAsync(submission, request.PartyKind, request.PartyId,
                request.EntryId.Trim().ToUpperInvariant(), reason, cancellationToken);
            return resolved ? Results.NoContent() :
                Results.NotFound(new { message = "Ovo podudaranje više nije aktivno na submissionu." });
        });
    }
}
