namespace UnderwritingSandbox.Application.Events;

public sealed record SubmissionCreatedV1(int BrokerId, string ClassOfBusiness);

public sealed record QuoteIssuedV1(int QuoteId, int QuoteOptionId);

public sealed record ControlsEvaluatedV1(
    string Stage,
    int? QuoteId,
    int? QuoteOptionId,
    int? BindRequestId,
    string OverallStatus,
    IReadOnlyList<ControlOutcomeV1> Checks);

public sealed record ControlOutcomeV1(string Code, string Status, string Message, int? RiskLocationId);

public sealed record PolicyBoundV1(
    int PolicyId,
    int BindRequestId,
    int QuoteId,
    int QuoteOptionId,
    string Region,
    string ClassOfBusiness,
    decimal BoundLimit);
