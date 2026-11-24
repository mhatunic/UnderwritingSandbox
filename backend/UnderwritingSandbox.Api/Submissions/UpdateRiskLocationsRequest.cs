namespace UnderwritingSandbox.Api.Submissions;

public sealed record UpdateRiskLocationsRequest(int? Version, RiskLocationEditRequest?[]? RiskLocations);

public sealed record RiskLocationEditRequest(int? Id, string? Name, string? CountryCode);
