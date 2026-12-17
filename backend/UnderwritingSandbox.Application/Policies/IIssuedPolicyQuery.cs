namespace UnderwritingSandbox.Application.Policies;

public sealed record IssuedPolicy(
    int PolicyId,
    string InsuredName,
    string BrokerName,
    DateTimeOffset IssuedAt,
    decimal BoundLimit,
    int SubmissionId,
    int QuoteId,
    int QuoteOptionId);

public interface IIssuedPolicyQuery
{
    Task<IReadOnlyList<IssuedPolicy>> GetAsync(CancellationToken cancellationToken);
}
