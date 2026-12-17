using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.UnitTests;

public sealed class MaximumLineSizeControlTests
{
    [Theory]
    [InlineData(ControlStage.Quote, 7_999_999, ControlStatus.Passed)]
    [InlineData(ControlStage.Quote, 8_000_000, ControlStatus.Passed)]
    [InlineData(ControlStage.Quote, 8_000_001, ControlStatus.Failed)]
    [InlineData(ControlStage.Bind, 7_999_999, ControlStatus.Passed)]
    [InlineData(ControlStage.Bind, 8_000_000, ControlStatus.Passed)]
    [InlineData(ControlStage.Bind, 8_000_001, ControlStatus.Failed)]
    public void ComparesOurShareWithTheMaximumForQuoteAndBind(ControlStage stage, int optionLimit,
        ControlStatus expected)
    {
        var result = MaximumLineSizeControl.Evaluate(stage, optionLimit, ownSharePercent: 60m, maximumLine: 4_800_000m);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void FractionalShareIsComparedBeforeDisplayRounding()
    {
        var result = MaximumLineSizeControl.Evaluate(ControlStage.Quote, 100.01m, ownSharePercent: 1m, maximumLine: 1m);

        Assert.Equal(ControlStatus.Failed, result.Status);
        Assert.Contains("(1.0001)", result.Message);
        Assert.Contains("(1)", result.Message);
    }

    [Fact]
    public void FullShareIsAllowedAtTheMaximum()
    {
        var result = MaximumLineSizeControl.Evaluate(ControlStage.Bind, 500_000m, ownSharePercent: 100m, maximumLine: 500_000m);

        Assert.Equal(ControlStatus.Passed, result.Status);
    }

    [Theory]
    [InlineData(0, 60, 100)]
    [InlineData(-1, 60, 100)]
    [InlineData(100, 0, 100)]
    [InlineData(100, -1, 100)]
    [InlineData(100, 101, 100)]
    [InlineData(100, 60, 0)]
    [InlineData(100, 60, -1)]
    public void InvalidAmountsOrShareFailTheControl(int optionLimit, int ownSharePercent, int maximumLine)
    {
        var result = MaximumLineSizeControl.Evaluate(ControlStage.Bind, optionLimit, ownSharePercent, maximumLine);

        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void NbiDoesNotApplyTheMaximumLineSizeControl()
    {
        var result = MaximumLineSizeControl.Evaluate(ControlStage.Nbi, 200_000m, ownSharePercent: 100m, maximumLine: 100_000m);

        Assert.Equal(ControlStatus.NotApplicable, result.Status);
    }
}
