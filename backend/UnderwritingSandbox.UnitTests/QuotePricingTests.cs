using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.UnitTests;

public sealed class QuotePricingTests
{
    [Fact]
    public void NewQuote_CalculatesPricesSeparatelyFromTheOfferedPremium()
    {
        var quote = new Quote(10, 11_000m, 1_000_000m, 10_000m);

        Assert.Equal(8_910m, quote.TechnicalPrice);
        Assert.Equal(9_900m, quote.BenchmarkPrice);
        Assert.Equal(11_000m, Assert.Single(quote.Options).Premium);
        Assert.False(quote.IsRenewal);
        Assert.Null(quote.ExpiringPremium);
        Assert.Null(quote.RateChangePercent);
    }

    [Fact]
    public void NewQuote_RoundsPricesToCents()
    {
        var quote = new Quote(10, 20m, 101.50m, 1m);

        Assert.Equal(0.90m, quote.TechnicalPrice);
        Assert.Equal(1.01m, quote.BenchmarkPrice);
    }

    [Fact]
    public void NewQuote_DoesNotCalculateNegativePricesWhenDeductibleExceedsLimit()
    {
        var quote = new Quote(10, 20m, 100m, 150m);

        Assert.Equal(0m, quote.TechnicalPrice);
        Assert.Equal(0m, quote.BenchmarkPrice);
    }

    [Theory]
    [InlineData(13_200, 10)]
    [InlineData(11_400, -5)]
    [InlineData(12_000, 0)]
    public void RenewalQuote_CalculatesRateChangeRelativeToExpiringPremium(int offeredPremium, int expectedPercent)
    {
        var quote = new Quote(10, offeredPremium, 1_000_000m, 10_000m,
            isRenewal: true, expiringPremium: 12_000m);

        Assert.True(quote.IsRenewal);
        Assert.Equal(12_000m, quote.ExpiringPremium);
        Assert.Equal((decimal)expectedPercent, quote.RateChangePercent);
    }

    [Fact]
    public void RenewalOverride_PreservesCalculatedRateAndUsesOverrideEvenWhenItIsZero()
    {
        var quote = new Quote(10, 13_200m, 1_000_000m, 10_000m,
            isRenewal: true, expiringPremium: 12_000m);

        quote.OverrideRateChange(0m, "  Adjusted for coverage changes.  ");

        Assert.Equal(10m, quote.RateChangePercent);
        Assert.Equal(0m, quote.RateChangeOverridePercent);
        Assert.Equal(0m, quote.EffectiveRateChangePercent);
        Assert.Equal("Adjusted for coverage changes.", quote.RateChangeOverrideComment);
    }

    [Fact]
    public void RenewalOverride_RejectsWhitespaceCommentWithoutChangingTheRate()
    {
        var quote = new Quote(10, 13_200m, 1_000_000m, 10_000m,
            isRenewal: true, expiringPremium: 12_000m);

        Assert.Throws<ArgumentException>(() => quote.OverrideRateChange(8m, "   "));
        Assert.Null(quote.RateChangeOverridePercent);
        Assert.Equal(10m, quote.EffectiveRateChangePercent);
    }

    [Fact]
    public void NewBusinessQuote_CannotOverrideRateChange()
    {
        var quote = new Quote(10, 13_200m, 1_000_000m, 10_000m);

        Assert.Throws<InvalidOperationException>(() => quote.OverrideRateChange(8m, "Adjusted."));
    }
}
