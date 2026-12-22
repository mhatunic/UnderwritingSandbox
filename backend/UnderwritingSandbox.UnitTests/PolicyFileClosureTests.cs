using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.PostBind;

namespace UnderwritingSandbox.UnitTests;

public sealed class PolicyFileClosureTests
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 12, 31, 15, 30, 0, TimeSpan.FromHours(2));

    [Fact]
    public void ReturnsOnlyOpenTasksUntilTheyAreCompleteAndKeepsTheFirstClosureTime()
    {
        var policy = CreatePersistedPolicy();
        var tasks = PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt, 30_000m, 25_000m);
        var documentation = tasks.Single(task => task.Type == PostBindTaskType.UploadDocumentation);
        var rationale = tasks.Single(task => task.Type == PostBindTaskType.UnderwritingRationale);
        documentation.CompleteDocumentation("wording.pdf", IssuedAt.AddDays(2));

        var blocked = Assert.IsType<PolicyFileClosureResult.Blocked>(policy.CloseFile(tasks, IssuedAt.AddDays(3)));
        Assert.Same(rationale, Assert.Single(blocked.OpenTasks));
        Assert.Null(policy.FileClosedAt);

        var closedAt = IssuedAt.AddDays(4);
        rationale.CompleteRationale("Redovno testiraju oporavak.", closedAt);

        var closed = Assert.IsType<PolicyFileClosureResult.Closed>(policy.CloseFile(tasks, closedAt));
        Assert.Equal(closedAt.ToUniversalTime(), closed.ClosedAt);
        Assert.Equal(TimeSpan.Zero, closed.ClosedAt.Offset);
        Assert.Equal(closed.ClosedAt, policy.FileClosedAt);
        Assert.Equal(closed, policy.CloseFile(tasks, closedAt.AddDays(1)));
    }

    [Fact]
    public void DoesNotCloseAPolicyWithoutRecordedTasks()
    {
        var policy = CreatePersistedPolicy();

        Assert.IsType<PolicyFileClosureResult.NoRecordedTasks>(policy.CloseFile([], IssuedAt.AddDays(1)));
        Assert.Null(policy.FileClosedAt);
    }

    [Fact]
    public void RejectsTasksFromAnotherPolicy()
    {
        var policy = CreatePersistedPolicy();
        var otherTasks = PostBindTask.CreateForIssuedPolicy(policy.Id + 1, IssuedAt, 25_000m, 25_000m);

        Assert.Throws<ArgumentException>("tasks", () => policy.CloseFile(otherTasks, IssuedAt.AddDays(1)));
        Assert.Null(policy.FileClosedAt);
    }

    private static Policy CreatePersistedPolicy()
    {
        var policy = new Policy(1, IssuedAt);
        // Simulate the identity assigned when EF saves an issued policy.
        typeof(Policy).GetProperty(nameof(Policy.Id))!.SetValue(policy, 42);
        return policy;
    }
}
