namespace UnderwritingSandbox.Domain.Binds;

public sealed class BindRequest
{
    public int Id { get; private set; }
    public int QuoteOptionId { get; private set; }
    public BindRequestStatus Status { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string[] RejectionReasons { get; private set; } = [];

    private BindRequest() { }

    public BindRequest(int quoteOptionId, DateTimeOffset requestedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quoteOptionId);

        QuoteOptionId = quoteOptionId;
        Status = BindRequestStatus.Requested;
        RequestedAt = requestedAt.ToUniversalTime();
    }

    public void Complete(DateTimeOffset completedAt, IReadOnlyList<string> rejectionReasons)
    {
        if (Status != BindRequestStatus.Requested)
            throw new InvalidOperationException("Only a requested Bind can be completed.");

        RejectionReasons = rejectionReasons.ToArray();
        Status = RejectionReasons.Length == 0 ? BindRequestStatus.Bound : BindRequestStatus.Rejected;
        CompletedAt = completedAt.ToUniversalTime();
    }
}
