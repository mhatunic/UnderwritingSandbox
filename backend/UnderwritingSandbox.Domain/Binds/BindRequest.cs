namespace UnderwritingSandbox.Domain.Binds;

public sealed class BindRequest
{
    public const string TimeoutReason = "Isteklo je vrijeme za obradu Bind zahtjeva.";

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

    public void StartChecking()
    {
        if (Status != BindRequestStatus.Requested)
            throw new InvalidOperationException("Only a requested Bind can start checking.");

        Status = BindRequestStatus.Checking;
    }

    public void Complete(DateTimeOffset completedAt, IReadOnlyList<string> rejectionReasons)
    {
        if (Status != BindRequestStatus.Checking)
            throw new InvalidOperationException("Only a Bind being checked can complete with a control outcome.");

        SetOutcome(completedAt, rejectionReasons.ToArray());
    }

    public void RejectAsTimedOut(DateTimeOffset completedAt)
    {
        if (Status is not (BindRequestStatus.Requested or BindRequestStatus.Checking))
            throw new InvalidOperationException("Only an active Bind can time out.");

        SetOutcome(completedAt, [TimeoutReason]);
    }

    private void SetOutcome(DateTimeOffset completedAt, string[] rejectionReasons)
    {
        RejectionReasons = rejectionReasons;
        Status = RejectionReasons.Length == 0 ? BindRequestStatus.Bound : BindRequestStatus.Rejected;
        CompletedAt = completedAt.ToUniversalTime();
    }
}
