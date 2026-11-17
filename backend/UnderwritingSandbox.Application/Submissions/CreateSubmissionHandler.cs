using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Domain.Insureds;

namespace UnderwritingSandbox.Application.Submissions;

public sealed class CreateSubmissionHandler
{
    private readonly ISubmissionRepository _repository;
    private readonly IBrokerRepository _brokers;

    public CreateSubmissionHandler(ISubmissionRepository repository, IBrokerRepository brokers)
    {
        _repository = repository;
        _brokers = brokers;
    }

    public async Task<Submission?> HandleAsync(
        string insuredName,
        int brokerId,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate)
    {
        var broker = await _brokers.FindAsync(brokerId);
        if (broker is null) return null;

        var submission = new Submission(
            broker,
            new Insured(insuredName),
            classOfBusiness.Trim(),
            limit,
            inceptionDate);

        return await _repository.AddAsync(submission);
    }
}
