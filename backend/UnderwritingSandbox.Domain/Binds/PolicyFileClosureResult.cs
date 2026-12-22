using UnderwritingSandbox.Domain.PostBind;

namespace UnderwritingSandbox.Domain.Binds;

public abstract record PolicyFileClosureResult
{
    public sealed record Closed(DateTimeOffset ClosedAt) : PolicyFileClosureResult;
    public sealed record Blocked(IReadOnlyList<PostBindTask> OpenTasks) : PolicyFileClosureResult;
    public sealed record NoRecordedTasks : PolicyFileClosureResult;
}
