namespace UnderwritingSandbox.Domain.PostBind;

public sealed class PostBindTask
{
    private const int DueAfterBindDays = 21;

    public int Id { get; private set; }
    public int PolicyId { get; private set; }
    public PostBindTaskType Type { get; private set; }
    public DateTimeOffset DueAt { get; private set; }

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
}
