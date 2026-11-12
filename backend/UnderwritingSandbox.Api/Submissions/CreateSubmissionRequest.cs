namespace UnderwritingSandbox.Api.Submissions;

public sealed record CreateSubmissionRequest(
    string? InsuredName,
    string? Broker,
    string? ClassOfBusiness,
    decimal? Limit,
    DateOnly? InceptionDate
);
