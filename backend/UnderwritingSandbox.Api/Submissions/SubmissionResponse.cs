using UnderwritingSandbox.Domain.Submissions;
namespace UnderwritingSandbox.Api.Submissions;

public sealed record SubmissionResponse(int Id, string InsuredName, string Broker,
    string ClassOfBusiness, decimal Limit, DateOnly InceptionDate, string Status,
    string? ProposedInsurerLegalEntityCode, IReadOnlyList<RiskLocationResponse> RiskLocations,
    IReadOnlyList<AdditionalPartyResponse> AdditionalParties, int Version)
{
    public static SubmissionResponse From(Submission submission) => new(
        submission.Id, submission.Insured.Name, submission.Broker.Name,
        submission.ClassOfBusiness, submission.Limit, submission.InceptionDate, submission.Status,
        submission.ProposedInsurerLegalEntityCode,
        submission.RiskLocations.OrderBy(location => location.Id)
            .Select(location => new RiskLocationResponse(location.Id, location.Name, location.CountryCode))
            .ToArray(),
        submission.AdditionalParties.OrderBy(party => party.Id)
            .Select(party => new AdditionalPartyResponse(party.Id, party.Name))
            .ToArray(), submission.Version);
}

public sealed record RiskLocationResponse(int Id, string Name, string CountryCode);
public sealed record AdditionalPartyResponse(int Id, string Name);
