namespace UnderwritingSandbox.Domain.Quotes;

public sealed class Quote
{
    private readonly List<QuoteOption> _options = [];

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public IReadOnlyList<QuoteOption> Options => _options.AsReadOnly();

    private Quote() { }

    public Quote(int submissionId, decimal premium, decimal limit, decimal deductible)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(submissionId);

        SubmissionId = submissionId;
        _options.Add(new QuoteOption(premium, limit, deductible));
    }
}
