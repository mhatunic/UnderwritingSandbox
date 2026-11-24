using UnderwritingSandbox.Domain.Submissions;
namespace UnderwritingSandbox.Api.Submissions;

public sealed record SubmissionResponse(int Id, string InsuredName, string Broker,
    string ClassOfBusiness, decimal Limit, DateOnly InceptionDate, string Status,
    string? ProposedInsurerLegalEntityCode)
{
    public static SubmissionResponse From(Submission submission) => new(
        submission.Id, submission.Insured.Name, submission.Broker.Name,
        submission.ClassOfBusiness, submission.Limit, submission.InceptionDate, submission.Status,
        submission.ProposedInsurerLegalEntityCode);
}
