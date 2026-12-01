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
}
