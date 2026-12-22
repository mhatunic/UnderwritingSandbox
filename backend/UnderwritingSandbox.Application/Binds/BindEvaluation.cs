using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.Application.Binds;

public abstract record BindEvaluation
{
    public const string WorkerActorId = "system:bind-worker";

    public UnderwritingEvent<ControlsEvaluatedV1>? ControlsEvent { get; init; }

    public sealed record Approved(int SubmissionId, int QuoteId, string Region, string ClassOfBusiness,
        decimal BoundLimit, decimal BoundOptionPremium) : BindEvaluation;

    public sealed record Rejected(IReadOnlyList<string> Reasons) : BindEvaluation;
}
