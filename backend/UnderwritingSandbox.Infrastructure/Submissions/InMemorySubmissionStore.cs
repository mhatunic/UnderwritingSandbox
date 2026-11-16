using System.Collections.Concurrent;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Infrastructure.Submissions;

public sealed class InMemorySubmissionStore : ISubmissionRepository
{
    private readonly ConcurrentDictionary<int, Submission> _submissions = new();
    private int _lastId;

    public Submission Add(Submission submission)
    {
        var id = Interlocked.Increment(ref _lastId);
        var savedSubmission = submission with { Id = id };

        if (!_submissions.TryAdd(savedSubmission.Id, savedSubmission))
        {
            throw new InvalidOperationException("Submission ID already exists.");
        }

        return savedSubmission;
    }

    public IReadOnlyList<Submission> GetAll()
    {
        return _submissions.Values.OrderBy(submission => submission.Id).ToArray();
    }
}
