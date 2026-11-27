namespace UnderwritingSandbox.Domain.Submissions;

public sealed class SanctionsFalsePositive
{
    public const int MaxReasonLength = 500;

    public int SubmissionId { get; private set; }
    public string PartyKind { get; private set; } = "";
    public int PartyId { get; private set; }
    public string EntryId { get; private set; } = "";
    public string Reason { get; private set; } = "";
    public DateTimeOffset ReviewedAt { get; private set; }

    private SanctionsFalsePositive() { }

    public SanctionsFalsePositive(int submissionId, string partyKind, int partyId, string entryId,
        string reason, DateTimeOffset reviewedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        reason = reason.Trim();
        if (reason.Length > MaxReasonLength)
            throw new ArgumentException($"Reason must be at most {MaxReasonLength} characters.", nameof(reason));

        SubmissionId = submissionId;
        PartyKind = partyKind;
        PartyId = partyId;
        EntryId = entryId;
        Reason = reason;
        ReviewedAt = reviewedAt;
    }
}
