using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Sanctions;

public sealed record SanctionsHit(string PartyKind, int PartyId, string PartyName, string EntryId,
    string EntryName, string? ReviewReason, DateTimeOffset? ReviewedAt);

public sealed class SanctionsScreening(ISanctionsList sanctionsList, ISanctionsFalsePositiveStore reviews)
{
    public async Task<bool> ResolveFalsePositiveAsync(Submission submission, string partyKind, int partyId,
        string entryId, string reason, CancellationToken cancellationToken)
    {
        var hits = await GetHitsAsync(submission, cancellationToken);
        var hit = hits.FirstOrDefault(hit => hit.PartyKind == partyKind && hit.PartyId == partyId &&
            hit.EntryId == entryId);
        if (hit is null) return false;

        if (hit.ReviewedAt is null)
            await reviews.AddIfMissingAsync(new(submission.Id, hit.PartyKind, hit.PartyId, hit.EntryId,
                reason, DateTimeOffset.UtcNow), cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<SanctionsHit>> GetHitsAsync(Submission submission,
        CancellationToken cancellationToken = default)
    {
        var hits = new List<SanctionsHit>();
        AddMatches(hits, "Insured", submission.InsuredId, submission.Insured.Name);
        foreach (var party in submission.AdditionalParties.OrderBy(party => party.Id))
            AddMatches(hits, "AdditionalParty", party.Id, party.Name);

        if (hits.Count == 0) return hits;

        var savedReviews = (await reviews.ListAsync(submission.Id, cancellationToken))
            .ToDictionary(review => (review.PartyKind, review.PartyId, review.EntryId));

        return hits.Select(hit => savedReviews.TryGetValue((hit.PartyKind, hit.PartyId, hit.EntryId), out var review)
            ? hit with { ReviewReason = review.Reason, ReviewedAt = review.ReviewedAt }
            : hit).ToArray();
    }

    private void AddMatches(List<SanctionsHit> hits, string partyKind, int partyId, string partyName)
    {
        foreach (var entry in sanctionsList.FindMatches(partyName))
            hits.Add(new(partyKind, partyId, partyName, entry.Id.ToUpperInvariant(), entry.Name, null, null));
    }
}
