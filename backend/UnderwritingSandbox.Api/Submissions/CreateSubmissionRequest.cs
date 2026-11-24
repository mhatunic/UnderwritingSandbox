namespace UnderwritingSandbox.Api.Submissions;

public sealed record CreateSubmissionRequest(
    string? InsuredName,
    int? BrokerId,
    string? ClassOfBusiness,
    decimal? Limit,
    DateOnly? InceptionDate,
    string? ProposedInsurerLegalEntityCode,
    RiskLocationRequest?[]? RiskLocations
);

public sealed record RiskLocationRequest(string? Name, string? CountryCode);
