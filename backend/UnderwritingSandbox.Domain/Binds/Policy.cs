using UnderwritingSandbox.Domain.PostBind;

namespace UnderwritingSandbox.Domain.Binds;

public sealed class Policy
{
    private DateTimeOffset? _fileClosedAt;

    public int Id { get; private set; }
    public int BindRequestId { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset? FileClosedAt => _fileClosedAt;

    private Policy() { }

    public Policy(int bindRequestId, DateTimeOffset issuedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bindRequestId);

        BindRequestId = bindRequestId;
        IssuedAt = issuedAt.ToUniversalTime();
    }

    public PolicyFileClosureResult CloseFile(IReadOnlyList<PostBindTask> tasks, DateTimeOffset closedAt)
    {
        if (Id <= 0)
            throw new InvalidOperationException("Only a persisted policy can close its file.");
        if (tasks.Any(task => task.PolicyId != Id))
            throw new ArgumentException("All post-bind tasks must belong to this policy.", nameof(tasks));

        if (FileClosedAt is { } existingClosedAt)
            return new PolicyFileClosureResult.Closed(existingClosedAt);
        if (tasks.Count == 0)
            return new PolicyFileClosureResult.NoRecordedTasks();

        var openTasks = tasks.Where(task => !task.IsCompleted).ToArray();
        if (openTasks.Length > 0)
            return new PolicyFileClosureResult.Blocked(openTasks);

        var fileClosedAt = closedAt.ToUniversalTime();
        _fileClosedAt = fileClosedAt;
        return new PolicyFileClosureResult.Closed(fileClosedAt);
    }
}
