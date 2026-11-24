using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public interface ISubmissionRepository
{
    // Returns null when multiple insured records match the submitted name.
    Task<Submission?> AddWithInsuredMatchAsync(
        Broker broker,
        string insuredName,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate,
        string? proposedInsurerLegalEntityCode,
        IReadOnlyList<RiskLocationInput> riskLocations,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Submission>> GetAllAsync();

    Task<Submission?> FindAsync(int id);
}
