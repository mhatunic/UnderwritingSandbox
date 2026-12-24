using UnderwritingSandbox.Application.Pagination;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public enum RiskLocationSaveResult
{
    Saved,
    NotFound,
    Conflict,
    InvalidLocationIds
}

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
        IReadOnlyList<string> additionalPartyNames,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Submission>> GetAllAsync(CancellationToken cancellationToken);

    Task<PageResult<SubmissionListItem>> GetPageAsync(PageRequest page, CancellationToken cancellationToken);

    Task<Submission?> FindAsync(int id);

    Task<RiskLocationSaveResult> SaveRiskLocationsAsync(
        int id, int expectedVersion, IReadOnlyList<RiskLocationEdit> edits, CancellationToken cancellationToken);
}
