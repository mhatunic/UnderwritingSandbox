namespace UnderwritingSandbox.Domain.PostBind;

public sealed class PostBindTask
{
    private const int DueAfterBindDays = 21;
    private DateTimeOffset? _completedAt;
    private string? _rationale;
    private string? _documentFileName;

    public int Id { get; private set; }
    public int PolicyId { get; private set; }
    public PostBindTaskType Type { get; private set; }
    public DateTimeOffset DueAt { get; private set; }
    public DateTimeOffset? CompletedAt => _completedAt;
    public string? Rationale => _rationale;
    public string? DocumentFileName => _documentFileName;
    public bool IsCompleted => CompletedAt.HasValue;

    private PostBindTask(int policyId, PostBindTaskType type, DateTimeOffset dueAt)
    {
        PolicyId = policyId;
        Type = type;
        DueAt = dueAt;
    }

    public static IReadOnlyList<PostBindTask> CreateForIssuedPolicy(int policyId, DateTimeOffset issuedAt,
        decimal boundOptionPremium, decimal rationalePremiumThreshold)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(policyId);
        ArgumentOutOfRangeException.ThrowIfNegative(boundOptionPremium);
        ArgumentOutOfRangeException.ThrowIfNegative(rationalePremiumThreshold);

        var dueAt = issuedAt.ToUniversalTime().AddDays(DueAfterBindDays);
        var documentation = new PostBindTask(policyId, PostBindTaskType.UploadDocumentation, dueAt);

        if (boundOptionPremium > rationalePremiumThreshold)
            return [documentation, new PostBindTask(policyId, PostBindTaskType.UnderwritingRationale, dueAt)];

        return [documentation];
    }

    public bool CompleteRationale(string rationale, DateTimeOffset completedAt)
    {
        if (Type != PostBindTaskType.UnderwritingRationale)
            throw new InvalidOperationException("Only an underwriting rationale task can receive a rationale.");
        if (IsCompleted)
            return false;

        ArgumentException.ThrowIfNullOrWhiteSpace(rationale);
        _rationale = rationale.Trim();
        _completedAt = completedAt.ToUniversalTime();
        return true;
    }

    public bool CompleteDocumentation(string storedFileName, DateTimeOffset completedAt)
    {
        if (Type != PostBindTaskType.UploadDocumentation)
            throw new InvalidOperationException("Only a documentation task can receive a document.");
        if (IsCompleted)
            return false;

        ArgumentException.ThrowIfNullOrWhiteSpace(storedFileName);
        _documentFileName = storedFileName.Trim();
        _completedAt = completedAt.ToUniversalTime();
        return true;
    }
}
