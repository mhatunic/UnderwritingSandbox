using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.UnitTests;

public sealed class BindRequestTests
{
    private static readonly DateTimeOffset RequestedAt = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void StartChecking_ChangesRequestedToChecking()
    {
        var request = new BindRequest(1, RequestedAt);

        Assert.Equal(BindRequestStatus.Requested, request.Status);
        request.StartChecking();

        Assert.Equal(BindRequestStatus.Checking, request.Status);
        Assert.Null(request.CompletedAt);
        Assert.Empty(request.RejectionReasons);
        Assert.Throws<InvalidOperationException>(request.StartChecking);
    }

    [Theory]
    [InlineData(false, BindRequestStatus.Bound)]
    [InlineData(true, BindRequestStatus.Rejected)]
    public void Complete_RequiresCheckingAndRecordsTheFinalOutcome(bool blocked, BindRequestStatus expectedStatus)
    {
        var request = new BindRequest(1, RequestedAt);
        var completedAt = RequestedAt.AddSeconds(5).ToOffset(TimeSpan.FromHours(1));
        string[] reasons = blocked ? ["Bind control failed."] : [];

        Assert.Throws<InvalidOperationException>(() => request.Complete(completedAt, reasons));
        request.StartChecking();
        request.Complete(completedAt, reasons);

        Assert.Equal(expectedStatus, request.Status);
        Assert.Equal(reasons, request.RejectionReasons);
        Assert.Equal(completedAt.UtcDateTime, request.CompletedAt!.Value.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, request.CompletedAt.Value.Offset);
        Assert.Throws<InvalidOperationException>(request.StartChecking);
        Assert.Throws<InvalidOperationException>(() => request.Complete(completedAt, []));
        Assert.Throws<InvalidOperationException>(() => request.RejectAsTimedOut(completedAt));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectAsTimedOut_RejectsAnActiveRequest(bool alreadyChecking)
    {
        var request = new BindRequest(1, RequestedAt);
        if (alreadyChecking)
            request.StartChecking();
        var completedAt = RequestedAt.AddMinutes(1);

        request.RejectAsTimedOut(completedAt);

        Assert.Equal(BindRequestStatus.Rejected, request.Status);
        Assert.Equal(completedAt, request.CompletedAt);
        Assert.Equal(BindRequest.TimeoutReason, Assert.Single(request.RejectionReasons));
        Assert.Throws<InvalidOperationException>(() => request.Complete(completedAt, []));
    }
}
