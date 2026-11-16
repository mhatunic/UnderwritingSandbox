using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public interface ISubmissionRepository
{
    Submission Create(
        string insuredName,
        string broker,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate);

    IReadOnlyList<Submission> GetAll();
}
