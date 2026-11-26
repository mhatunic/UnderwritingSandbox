using UnderwritingSandbox.Domain.Submissions;
namespace UnderwritingSandbox.Api.Submissions;

public sealed record SubmissionResponse(int Id, string InsuredName, string Broker,
    string ClassOfBusiness, decimal Limit, DateOnly InceptionDate, string Status,
    string? ProposedInsurerLegalEntityCode, IReadOnlyList<RiskLocationResponse> RiskLocations, int Version)
{
    public static SubmissionResponse From(Submission submission) => new(
        submission.Id, submission.Insured.Name, submission.Broker.Name,
        submission.ClassOfBusiness, submission.Limit, submission.InceptionDate, submission.Status,
        submission.ProposedInsurerLegalEntityCode,
        submission.RiskLocations.OrderBy(location => location.Id)
            .Select(location => new RiskLocationResponse(location.Id, location.Name, location.CountryCode))
            .ToArray(), submission.Version);
}

public sealed record RiskLocationResponse(int Id, string Name, string CountryCode);
