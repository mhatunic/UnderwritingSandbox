using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Submissions;

public interface ISubmissionRepository
{
    Task<Submission> AddAsync(Submission submission);

    Task<IReadOnlyList<Submission>> GetAllAsync();

    Task<Submission?> FindAsync(int id);
}
