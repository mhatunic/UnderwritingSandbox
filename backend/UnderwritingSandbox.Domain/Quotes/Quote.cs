namespace UnderwritingSandbox.Domain.Quotes;

public sealed class Quote
{
    private readonly List<QuoteOption> _options = [];

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public decimal? TechnicalPrice { get; private set; }
    public decimal? BenchmarkPrice { get; private set; }
    public bool? IsRenewal { get; private set; }
    public decimal? ExpiringPremium { get; private set; }
    public decimal? RateChangePercent { get; private set; }
    public IReadOnlyList<QuoteOption> Options => _options.AsReadOnly();

    private Quote() { }

    public Quote(int submissionId, decimal premium, decimal limit, decimal deductible,
        bool isRenewal = false, decimal? expiringPremium = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(submissionId);

        SubmissionId = submissionId;
        var firstOption = new QuoteOption(premium, limit, deductible);
        _options.Add(firstOption);
        (TechnicalPrice, BenchmarkPrice) = QuoteRater.Calculate(firstOption);

        IsRenewal = isRenewal;
        if (isRenewal)
        {
            var previousPremium = expiringPremium ?? throw new ArgumentNullException(nameof(expiringPremium));
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(previousPremium, nameof(expiringPremium));
            ExpiringPremium = previousPremium;
            RateChangePercent = decimal.Round(
                (firstOption.Premium - previousPremium) / previousPremium * 100m,
                2, MidpointRounding.AwayFromZero);
        }
        else if (expiringPremium is not null)
        {
            throw new ArgumentException("Expiring premium is only valid for a renewal.", nameof(expiringPremium));
        }
    }
}
