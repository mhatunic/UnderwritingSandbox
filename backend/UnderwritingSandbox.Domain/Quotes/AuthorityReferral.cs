namespace UnderwritingSandbox.Domain.Quotes;

public sealed class AuthorityReferral
{
    public const decimal MaximumLimit = 9_999_999_999_999_999.99m;

    public int Id { get; private set; }
    public int QuoteOptionId { get; private set; }
    public string UnderwriterId { get; private set; } = null!;
    public decimal RequestedLimit { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public string? ApproverId { get; private set; }
    public decimal? ApprovedLimit { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }

    private AuthorityReferral() { }

    public AuthorityReferral(int quoteOptionId, string underwriterId, decimal requestedLimit, DateTimeOffset requestedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quoteOptionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(underwriterId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestedLimit);

        QuoteOptionId = quoteOptionId;
        UnderwriterId = underwriterId;
        RequestedLimit = requestedLimit;
        RequestedAt = requestedAt;
    }

    public void Approve(string approverId, decimal approvedLimit, DateTimeOffset approvedAt)
    {
        if (ApprovedAt is not null)
            throw new InvalidOperationException("Referral has already been approved.");

        ArgumentException.ThrowIfNullOrWhiteSpace(approverId);
        if (string.Equals(UnderwriterId, approverId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Underwriters cannot approve their own referrals.");

        if (approvedLimit < RequestedLimit || approvedLimit > MaximumLimit || decimal.Round(approvedLimit, 2) != approvedLimit)
            throw new ArgumentOutOfRangeException(nameof(approvedLimit));

        ApproverId = approverId;
        ApprovedLimit = approvedLimit;
        ApprovedAt = approvedAt;
    }
}
