using UnderwritingSandbox.Domain.PostBind;

namespace UnderwritingSandbox.UnitTests;

public sealed class PostBindTaskTests
{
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
}
