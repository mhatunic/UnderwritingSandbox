namespace UnderwritingSandbox.Application.Binds;

public abstract record BindEvaluation
{
    public sealed record Approved(int SubmissionId, int QuoteId, string Region, string ClassOfBusiness,
        decimal BoundLimit) : BindEvaluation;

    public sealed record Rejected(IReadOnlyList<string> Reasons) : BindEvaluation;
}
