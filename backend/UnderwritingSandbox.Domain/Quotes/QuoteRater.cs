namespace UnderwritingSandbox.Domain.Quotes;

internal static class QuoteRater
{
    private const decimal TechnicalRate = 0.009m;
    private const decimal BenchmarkRate = 0.010m;

    public static (decimal TechnicalPrice, decimal BenchmarkPrice) Calculate(QuoteOption option)
    {
        var insuredAmount = Math.Max(0m, option.Limit - option.Deductible);

        return (decimal.Round(insuredAmount * TechnicalRate, 2, MidpointRounding.AwayFromZero),
            decimal.Round(insuredAmount * BenchmarkRate, 2, MidpointRounding.AwayFromZero));
    }
}
