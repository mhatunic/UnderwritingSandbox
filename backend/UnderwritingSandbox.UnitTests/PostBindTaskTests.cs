using UnderwritingSandbox.Domain.PostBind;

namespace UnderwritingSandbox.UnitTests;

public sealed class PostBindTaskTests
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 12, 31, 15, 30, 0, TimeSpan.FromHours(2));

    [Theory]
    [InlineData(0, false)]
    [InlineData(24_999, false)]
    [InlineData(25_000, false)]
    [InlineData(25_001, true)]
    public void CreatesRationaleOnlyWhenTheBoundPremiumExceedsTheThreshold(int premium, bool expectsRationale)
    {
        var issuedAt = new DateTimeOffset(2026, 12, 31, 15, 30, 0, TimeSpan.FromHours(2));

        var tasks = PostBindTask.CreateForIssuedPolicy(42, issuedAt, premium, rationalePremiumThreshold: 25_000m);

        Assert.Equal(expectsRationale ? 2 : 1, tasks.Count);
        Assert.Single(tasks, task => task.Type == PostBindTaskType.UploadDocumentation);
        Assert.Equal(expectsRationale, tasks.Any(task => task.Type == PostBindTaskType.UnderwritingRationale));

        var expectedDueAt = new DateTimeOffset(2027, 1, 21, 13, 30, 0, TimeSpan.Zero);
        Assert.All(tasks, task =>
        {
            Assert.Equal(42, task.PolicyId);
            Assert.Equal(expectedDueAt, task.DueAt);
            Assert.Equal(TimeSpan.Zero, task.DueAt.Offset);
        });
    }

    [Theory]
    [InlineData(0, 100, 50, "policyId")]
    [InlineData(42, -1, 50, "boundOptionPremium")]
    [InlineData(42, 100, -1, "rationalePremiumThreshold")]
    public void RejectsInvalidPolicyInputs(int policyId, int premium, int threshold, string invalidParameter)
    {
        var issuedAt = new DateTimeOffset(2026, 12, 31, 13, 30, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(invalidParameter,
            () => PostBindTask.CreateForIssuedPolicy(policyId, issuedAt, premium, threshold));
    }

    [Fact]
    public void CompletingARationalePreservesTheFirstTextAndCompletionTime()
    {
        var task = PostBindTask.CreateForIssuedPolicy(42, IssuedAt, 30_000m, 25_000m)
            .Single(task => task.Type == PostBindTaskType.UnderwritingRationale);
        var completedAt = IssuedAt.AddDays(2);

        Assert.False(task.IsCompleted);
        Assert.True(task.CompleteRationale("  Redovno testiraju oporavak.  ", completedAt));
        Assert.False(task.CompleteRationale("Ponovljeni zahtjev", completedAt.AddDays(1)));

        Assert.True(task.IsCompleted);
        Assert.Equal("Redovno testiraju oporavak.", task.Rationale);
        Assert.Equal(completedAt.UtcDateTime, task.CompletedAt?.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, task.CompletedAt?.Offset);
    }

    [Fact]
    public void CompletingDocumentationPreservesTheFirstFileNameAndCompletionTime()
    {
        var task = Assert.Single(PostBindTask.CreateForIssuedPolicy(42, IssuedAt, 25_000m, 25_000m));
        var completedAt = IssuedAt.AddDays(3);

        Assert.True(task.CompleteDocumentation("wording.pdf", completedAt));
        Assert.False(task.CompleteDocumentation("replacement.pdf", completedAt.AddDays(1)));

        Assert.True(task.IsCompleted);
        Assert.Equal("wording.pdf", task.DocumentFileName);
        Assert.Equal(completedAt.ToUniversalTime(), task.CompletedAt);
    }

    [Fact]
    public void MissingEvidenceOrTheWrongEvidenceTypeLeavesTasksOpen()
    {
        var tasks = PostBindTask.CreateForIssuedPolicy(42, IssuedAt, 30_000m, 25_000m);
        var documentation = tasks.Single(task => task.Type == PostBindTaskType.UploadDocumentation);
        var rationale = tasks.Single(task => task.Type == PostBindTaskType.UnderwritingRationale);

        Assert.Throws<ArgumentException>("storedFileName", () => documentation.CompleteDocumentation(" ", IssuedAt));
        Assert.Throws<ArgumentException>("rationale", () => rationale.CompleteRationale(" ", IssuedAt));
        Assert.Throws<InvalidOperationException>(() => documentation.CompleteRationale("Text", IssuedAt));
        Assert.Throws<InvalidOperationException>(() => rationale.CompleteDocumentation("wording.pdf", IssuedAt));
        Assert.All(tasks, task => Assert.False(task.IsCompleted));
    }
}
