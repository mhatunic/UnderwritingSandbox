using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Api.Sanctions;

internal static class SanctionsEndpoints
{
    private sealed record ResolveHitRequest(string? PartyKind, int PartyId, string? EntryId, string? Reason);
    private sealed record AttestRequest(string? Snapshot);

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

        group.MapGet("/review", async Task<IResult> (int id, ISubmissionRepository submissions,
            SanctionsScreening screening, CancellationToken cancellationToken) =>
        {
            var submission = await submissions.FindAsync(id);
            return submission is null ? Results.NotFound() :
                Results.Ok(await screening.GetReviewAsync(submission, cancellationToken));
        });

        group.MapPost("/attestation", async Task<IResult> (int id, AttestRequest request,
            ISubmissionRepository submissions, SanctionsScreening screening, CancellationToken cancellationToken) =>
        {
            if (request.Snapshot is not { Length: SanctionsAttestation.SnapshotLength } ||
                !request.Snapshot.All(Uri.IsHexDigit))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["snapshot"] = ["Pošalji identifikator učitane sanctions provjere."]
                });

            var submission = await submissions.FindAsync(id);
            if (submission is null) return Results.NotFound();

            var result = await screening.AttestAsync(submission, request.Snapshot, cancellationToken);
            return result switch
            {
                AttestationResult.Saved => Results.NoContent(),
                AttestationResult.ScreeningChanged => Results.Problem(
                    detail: "Sanctions provjera se promijenila. Osvježi podatke prije potvrde.",
                    statusCode: StatusCodes.Status409Conflict),
                AttestationResult.UnresolvedHits => Results.Problem(
                    detail: "Razriješi sva sanctions podudaranja prije potvrde.",
                    statusCode: StatusCodes.Status409Conflict),
                _ => throw new InvalidOperationException("Unknown sanctions attestation result.")
            };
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
