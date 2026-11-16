using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public interface ISubmissionRepository
{
    Submission Add(Submission submission);

    IReadOnlyList<Submission> GetAll();
}
