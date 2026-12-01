using UnderwritingSandbox.Application.Quotes;

namespace UnderwritingSandbox.Api.Authority;

internal static class AuthorityReferralEndpoints
{
    private sealed record ApproveReferralRequest(decimal? ApprovedLimit);

    public static void MapAuthorityReferralEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/submissions/authority-referrals", async Task<IResult> (
            AuthorityReferralHandler handler, CancellationToken cancellationToken) =>
        {
            var queue = await handler.GetPendingAsync(cancellationToken);
            return queue is not null ? Results.Ok(queue) : Results.Json(
                new { message = "Demo approver nema ovlasti za pregled zahtjeva." },
                statusCode: StatusCodes.Status403Forbidden);
        });

        var group = app.MapGroup("/submissions/{submissionId:int}/quotes/{quoteId:int}/options/{optionId:int}/referrals");

        group.MapGet("", async (int submissionId, int quoteId, int optionId, AuthorityReferralHandler handler,
            CancellationToken cancellationToken) =>
            ToResponse(await handler.GetAsync(submissionId, quoteId, optionId, cancellationToken)));

        group.MapPost("", async (int submissionId, int quoteId, int optionId, AuthorityReferralHandler handler,
            CancellationToken cancellationToken) =>
            ToResponse(await handler.ReferAsync(submissionId, quoteId, optionId, cancellationToken)));

        group.MapPost("/{referralId:int}/approval", async (
            int submissionId, int quoteId, int optionId, int referralId, ApproveReferralRequest request,
            AuthorityReferralHandler handler, CancellationToken cancellationToken) =>
            ToResponse(await handler.ApproveAsync(
                submissionId, quoteId, optionId, referralId, request.ApprovedLimit, cancellationToken)));
    }

    private static IResult ToResponse(AuthorityReferralResult result) => result.Status switch
    {
        AuthorityReferralStatus.Success => Results.Ok(new { referral = result.Referral }),
        AuthorityReferralStatus.Created => Results.Json(new { referral = result.Referral },
            statusCode: StatusCodes.Status201Created),
        AuthorityReferralStatus.NotFound => Results.NotFound(new { message = "Quote opcija ili referral nije pronađen." }),
        AuthorityReferralStatus.InvalidLimit => Results.ValidationProblem(
            new Dictionary<string, string[]> { ["approvedLimit"] = [result.Message!] }),
        AuthorityReferralStatus.Forbidden => Results.Json(
            new { message = result.Message ?? "Demo korisnik nema ovlasti za ovu odluku." },
            statusCode: StatusCodes.Status403Forbidden),
        AuthorityReferralStatus.Conflict => Results.Conflict(new { message = result.Message }),
        _ => throw new InvalidOperationException("Unknown authority referral result.")
    };
}
