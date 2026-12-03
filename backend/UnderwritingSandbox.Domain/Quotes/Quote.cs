namespace UnderwritingSandbox.Domain.Quotes;

public sealed class Quote
{
    public const int RateChangeOverrideCommentMaxLength = 500;
    public const decimal MinimumRateChangePercent = -100m;
    public const decimal MaximumRateChangePercent = 99_999_999_999_999_999_999.99m;

    private readonly List<QuoteOption> _options = [];

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public decimal? TechnicalPrice { get; private set; }
    public decimal? BenchmarkPrice { get; private set; }
    public bool? IsRenewal { get; private set; }
    public decimal? ExpiringPremium { get; private set; }
    public decimal? RateChangePercent { get; private set; }
    public decimal? RateChangeOverridePercent { get; private set; }
    public string? RateChangeOverrideComment { get; private set; }
    public decimal? EffectiveRateChangePercent => RateChangeOverridePercent ?? RateChangePercent;
    public IReadOnlyList<QuoteOption> Options => _options.AsReadOnly();

    private Quote() { }

    public Quote(int submissionId, decimal premium, decimal limit, decimal deductible,
        bool isRenewal = false, decimal? expiringPremium = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(submissionId);

        SubmissionId = submissionId;
        var firstOption = AddOption(premium, limit, deductible);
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

    public QuoteOption AddOption(decimal premium, decimal limit, decimal deductible)
    {
        var option = new QuoteOption(premium, limit, deductible);
        _options.Add(option);
        return option;
    }

    public void OverrideRateChange(decimal rateChangePercent, string comment)
    {
        if (IsRenewal != true || RateChangePercent is null)
            throw new InvalidOperationException("Rate change can only be overridden for a priced renewal.");

        if (!IsValidRateChangeOverride(rateChangePercent))
            throw new ArgumentOutOfRangeException(nameof(rateChangePercent));

        ArgumentException.ThrowIfNullOrWhiteSpace(comment);
        var trimmedComment = comment.Trim();
        if (trimmedComment.Length > RateChangeOverrideCommentMaxLength)
            throw new ArgumentOutOfRangeException(nameof(comment));

        RateChangeOverridePercent = rateChangePercent;
        RateChangeOverrideComment = trimmedComment;
    }

    public static bool IsValidRateChangeOverride(decimal value) =>
        value is >= MinimumRateChangePercent and <= MaximumRateChangePercent && decimal.Round(value, 2) == value;
}
