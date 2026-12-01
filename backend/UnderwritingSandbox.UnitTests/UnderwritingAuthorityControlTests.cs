using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.UnitTests;

public sealed class UnderwritingAuthorityControlTests
{
    [Theory]
    [InlineData(ControlStage.Quote, 4_999_999, ControlStatus.Passed)]
    [InlineData(ControlStage.Quote, 5_000_000, ControlStatus.Passed)]
    [InlineData(ControlStage.Quote, 5_000_001, ControlStatus.Amber)]
    [InlineData(ControlStage.Bind, 4_999_999, ControlStatus.Passed)]
    [InlineData(ControlStage.Bind, 5_000_000, ControlStatus.Passed)]
    [InlineData(ControlStage.Bind, 5_000_001, ControlStatus.Failed)]
    public void Evaluate_ComparesQuoteLimitWithAuthorityLimit(
        ControlStage stage, int quoteLimit, ControlStatus expected)
    {
        var result = UnderwritingAuthorityControl.Evaluate(stage, quoteLimit, 5_000_000m);

        Assert.Equal(expected, result.Status);
    }

    [Theory]
    [InlineData(ControlStage.Quote)]
    [InlineData(ControlStage.Bind)]
    public void Evaluate_FailsWhenAuthorityLimitIsMissing(ControlStage stage)
    {
        var result = UnderwritingAuthorityControl.Evaluate(stage, 1_000_000m, authorityLimit: null);

        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void Evaluate_ExcludesNbi()
    {
        var result = UnderwritingAuthorityControl.Evaluate(ControlStage.Nbi, 6_500_000m, 5_000_000m);

        Assert.Equal(ControlStatus.NotApplicable, result.Status);
    }

    [Theory]
    [InlineData(7_000_000, ControlStatus.Passed)]
    [InlineData(7_500_000, ControlStatus.Passed)]
    [InlineData(7_500_001, ControlStatus.Failed)]
    public void Evaluate_AtBindAppliesApprovalUpToItsCeiling(int quoteLimit, ControlStatus expected)
    {
        var result = UnderwritingAuthorityControl.Evaluate(ControlStage.Bind, quoteLimit, 5_000_000m, 7_500_000m);

        Assert.Equal(expected, result.Status);
    }
}
