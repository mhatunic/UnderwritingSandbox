using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Application.Brokers;

namespace UnderwritingSandbox.Application.Submissions;

public abstract record CreateSubmissionResult
{
    public sealed record Created(Submission Submission) : CreateSubmissionResult;
    public sealed record InvalidBroker : CreateSubmissionResult;
    public sealed record AmbiguousInsuredName : CreateSubmissionResult;
}

public sealed class CreateSubmissionHandler
{
    private readonly ISubmissionRepository _repository;
    private readonly IBrokerRepository _brokers;

    public CreateSubmissionHandler(ISubmissionRepository repository, IBrokerRepository brokers)
    {
        _repository = repository;
        _brokers = brokers;
    }

    public async Task<CreateSubmissionResult> HandleAsync(
        string insuredName,
        int brokerId,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate,
        CancellationToken cancellationToken)
    {
        var broker = await _brokers.FindAsync(brokerId);
        if (broker is null) return new CreateSubmissionResult.InvalidBroker();

        var submission = await _repository.AddWithInsuredMatchAsync(
            broker,
            insuredName,
            classOfBusiness.Trim(),
            limit,
            inceptionDate,
            cancellationToken);

        return submission is null
            ? new CreateSubmissionResult.AmbiguousInsuredName()
            : new CreateSubmissionResult.Created(submission);
    }
}
