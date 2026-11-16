using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public sealed class CreateSubmissionHandler
{
    private readonly ISubmissionRepository _repository;

    public CreateSubmissionHandler(ISubmissionRepository repository)
    {
        _repository = repository;
    }

    public Submission Handle(
        string insuredName,
        string broker,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate)
    {
        var submission = new Submission(
            0,
            insuredName.Trim(),
            broker.Trim(),
            classOfBusiness.Trim(),
            limit,
            inceptionDate,
            "Submitted");

        return _repository.Add(submission);
    }
}
