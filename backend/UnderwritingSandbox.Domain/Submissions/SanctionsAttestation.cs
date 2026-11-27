namespace UnderwritingSandbox.Domain.Submissions;

public sealed class SanctionsAttestation
{
    public const int SnapshotLength = 64;

    public int SubmissionId { get; }
    public string Snapshot { get; }
    public DateTimeOffset AttestedAt { get; }

    public SanctionsAttestation(int submissionId, string snapshot, DateTimeOffset attestedAt)
    {
        SubmissionId = submissionId;
        Snapshot = snapshot;
        AttestedAt = attestedAt;
    }
}
