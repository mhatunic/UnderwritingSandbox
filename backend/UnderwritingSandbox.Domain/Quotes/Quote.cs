namespace UnderwritingSandbox.Domain.Quotes;

public sealed class Quote
{
    private readonly List<QuoteOption> _options = [];

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public decimal? TechnicalPrice { get; private set; }
    public decimal? BenchmarkPrice { get; private set; }
    public IReadOnlyList<QuoteOption> Options => _options.AsReadOnly();

    private Quote() { }

    public Quote(int submissionId, decimal premium, decimal limit, decimal deductible)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(submissionId);

        SubmissionId = submissionId;
        var firstOption = new QuoteOption(premium, limit, deductible);
        _options.Add(firstOption);
        (TechnicalPrice, BenchmarkPrice) = QuoteRater.Calculate(firstOption);
    }
}
