namespace UnderwritingSandbox.Domain.Submissions;

public sealed record Submission(
    int Id,
    string InsuredName,
    string Broker,
    string ClassOfBusiness,
    decimal Limit,
    DateOnly InceptionDate,
    string Status
);
