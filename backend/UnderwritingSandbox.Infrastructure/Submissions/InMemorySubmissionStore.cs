using System.Collections.Concurrent;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Infrastructure.Submissions;

public sealed class InMemorySubmissionStore : ISubmissionRepository
{
    private readonly ConcurrentDictionary<int, Submission> _submissions = new();
    private int _lastId;

    public Submission Create(
        string insuredName,
        string broker,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate)
    {
        var id = Interlocked.Increment(ref _lastId);
        var submission = new Submission(
            id, insuredName, broker, classOfBusiness, limit, inceptionDate, "Submitted");

        if (!_submissions.TryAdd(submission.Id, submission))
        {
            throw new InvalidOperationException("Submission ID already exists.");
        }

        return submission;
    }

    public IReadOnlyList<Submission> GetAll()
    {
        return _submissions.Values.OrderBy(submission => submission.Id).ToArray();
    }
}
