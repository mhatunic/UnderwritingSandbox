using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.UnitTests;

public sealed class QuotePricingControlTests
{
    [Fact]
    public void BindPricing_FailsWithoutASelectedQuote()
    {
        var result = QuotePricingControl.Evaluate(null);

        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void BindPricing_PassesForNewBusinessWithoutRateChange()
    {
        var quote = new Quote(10, 11_000m, 1_000_000m, 10_000m);

        var result = QuotePricingControl.Evaluate(quote);

        Assert.Null(quote.EffectiveRateChangePercent);
        Assert.Equal(ControlStatus.Passed, result.Status);
    }

    [Fact]
    public void BindPricing_PassesWhenCalculatedPricesAndRateChangeAreZero()
    {
        var quote = new Quote(10, 12_000m, 100m, 100m,
            isRenewal: true, expiringPremium: 12_000m);

        var result = QuotePricingControl.Evaluate(quote);

        Assert.Equal(0m, quote.TechnicalPrice);
        Assert.Equal(0m, quote.BenchmarkPrice);
        Assert.Equal(0m, quote.EffectiveRateChangePercent);
        Assert.Equal(ControlStatus.Passed, result.Status);
    }
}
