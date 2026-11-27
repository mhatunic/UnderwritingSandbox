using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Application.Licensing;

namespace UnderwritingSandbox.Application.Submissions;

public abstract record CreateSubmissionResult
{
    public sealed record Created(Submission Submission) : CreateSubmissionResult;
    public sealed record InvalidBroker : CreateSubmissionResult;
    public sealed record InvalidInsurerLegalEntity : CreateSubmissionResult;
    public sealed record AmbiguousInsuredName : CreateSubmissionResult;
}

public sealed class CreateSubmissionHandler(
    ISubmissionRepository repository, IBrokerRepository brokers, IInsurerLegalEntityCatalog legalEntities)
{
    public async Task<CreateSubmissionResult> HandleAsync(
        string insuredName,
        int brokerId,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate,
        string? proposedInsurerLegalEntityCode,
        IReadOnlyList<RiskLocationInput> riskLocations,
        IReadOnlyList<string> additionalPartyNames,
        CancellationToken cancellationToken)
    {
        var legalEntity = proposedInsurerLegalEntityCode is null
            ? null
            : legalEntities.Find(proposedInsurerLegalEntityCode);
        if (proposedInsurerLegalEntityCode is not null && legalEntity is null)
            return new CreateSubmissionResult.InvalidInsurerLegalEntity();

        var broker = await brokers.FindAsync(brokerId);
        if (broker is null) return new CreateSubmissionResult.InvalidBroker();

        var submission = await repository.AddWithInsuredMatchAsync(
            broker,
            insuredName,
            classOfBusiness.Trim(),
            limit,
            inceptionDate,
            legalEntity?.Code,
            riskLocations,
            additionalPartyNames,
            cancellationToken);

        return submission is null
            ? new CreateSubmissionResult.AmbiguousInsuredName()
            : new CreateSubmissionResult.Created(submission);
    }
}
