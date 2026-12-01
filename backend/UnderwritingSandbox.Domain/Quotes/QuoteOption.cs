namespace UnderwritingSandbox.Domain.Quotes;

public sealed class QuoteOption
{
    public int Id { get; private set; }
    public int QuoteId { get; private set; }
    public decimal Premium { get; private set; }
    public decimal Limit { get; private set; }
    public decimal Deductible { get; private set; }

    private QuoteOption() { }

    internal QuoteOption(decimal premium, decimal limit, decimal deductible)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(premium);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        ArgumentOutOfRangeException.ThrowIfNegative(deductible);

        Premium = premium;
        Limit = limit;
        Deductible = deductible;
    }
}
