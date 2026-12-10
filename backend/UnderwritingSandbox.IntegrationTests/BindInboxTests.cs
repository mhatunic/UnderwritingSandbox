using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Binds;
using UnderwritingSandbox.Infrastructure.Quotes;
using UnderwritingSandbox.Infrastructure.Submissions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindInboxTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task RepeatedDeliveryOfSameMessageCreatesOnlyOnePolicy()
    {
        var message = await CreateRequestAsync();
        var messageId = $"bind-requested:{message.BindRequestId}";
        var control = new PassingControl();

        await DeliverAsync(message, messageId, control);
        await DeliverAsync(message, messageId, control);

        Assert.Equal(1, control.Evaluations);
        await AssertBoundOnceAsync(message.BindRequestId, messageId);
    }

    [Fact]
    public async Task ConcurrentDeliveriesCommitOnlyOnePolicyAndInboxEntry()
    {
        var message = await CreateRequestAsync();
        var messageId = $"bind-requested:{message.BindRequestId}";
        var control = new PassingControl(requiredEvaluations: 2);

        await Task.WhenAll(DeliverAsync(message, messageId, control), DeliverAsync(message, messageId, control));

        Assert.Equal(2, control.Evaluations);
        await AssertBoundOnceAsync(message.BindRequestId, messageId);
    }

    [Fact]
    public async Task FailedPolicyInsertLeavesCheckingAndRedeliveryCanComplete()
    {
        var message = await CreateRequestAsync();
        var messageId = $"bind-requested:{message.BindRequestId}";
        var control = new PassingControl(beforeResult: async () =>
        {
            await using var observer = database.CreateContext();
            var status = await observer.BindRequests
                .Where(row => row.Id == message.BindRequestId)
                .Select(row => row.Status)
                .SingleAsync();
            Assert.Equal(BindRequestStatus.Checking, status);
        });

        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Policies" ADD CONSTRAINT "TestBlockNewPolicies" CHECK ("BindRequestId" < 0) NOT VALID
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => DeliverAsync(message, messageId, control));

            var request = await context.BindRequests.AsNoTracking().SingleAsync(row => row.Id == message.BindRequestId);
            Assert.Equal(BindRequestStatus.Checking, request.Status);
            Assert.Null(request.CompletedAt);
            Assert.False(await context.Policies.AnyAsync(policy => policy.BindRequestId == message.BindRequestId));
            Assert.False(await context.InboxMessages.AnyAsync(inbox => inbox.MessageId == messageId));
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("""
                ALTER TABLE "Policies" DROP CONSTRAINT "TestBlockNewPolicies"
                """);
        }

        await DeliverAsync(message, messageId, control);

        Assert.Equal(2, control.Evaluations);
        await AssertBoundOnceAsync(message.BindRequestId, messageId);
    }

    private async Task<BindRequested> CreateRequestAsync()
    {
        await using var context = database.CreateContext();
        var submission = new Submission(new Broker("Test broker"), new Insured("Test insured"),
            "Cyber", 100_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 1_000m, 100_000m, 500m);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var request = new BindRequest(quote.Options[0].Id, TimeProvider.System.GetUtcNow());
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();
        return new BindRequested(request.Id);
    }

    private async Task DeliverAsync(BindRequested message, string messageId, PassingControl control)
    {
        await using var context = database.CreateContext();
        var handler = new ProcessBindRequestHandler(new EfBindRequestStore(context), new EfQuoteRepository(context),
            new EfSubmissionRepository(context), new ControlsEngine([control], NullLogger<ControlsEngine>.Instance),
            TimeProvider.System, NullLogger<ProcessBindRequestHandler>.Instance);

        await handler.HandleAsync(message, messageId, "EUROPE", CancellationToken.None);
    }

    private async Task AssertBoundOnceAsync(int requestId, string messageId)
    {
        await using var context = database.CreateContext();
        var request = await context.BindRequests.SingleAsync(row => row.Id == requestId);
        var policy = Assert.Single(await context.Policies.Where(row => row.BindRequestId == requestId).ToListAsync());
        var inbox = Assert.Single(await context.InboxMessages.Where(row => row.BindRequestId == requestId).ToListAsync());

        Assert.Equal(BindRequestStatus.Bound, request.Status);
        Assert.Equal(messageId, inbox.MessageId);
        Assert.Equal(request.CompletedAt, policy.IssuedAt);
        Assert.Equal(request.CompletedAt, inbox.ProcessedAt);
    }

    private sealed class PassingControl(int requiredEvaluations = 1, Func<Task>? beforeResult = null) : ISubmissionControl
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _evaluations;

        public string Code => "TEST_PASSED";
        public int Evaluations => Volatile.Read(ref _evaluations);

        public async Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
        {
            if (Interlocked.Increment(ref _evaluations) == requiredEvaluations)
                _ready.TrySetResult();

            await _ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (beforeResult is not null)
                await beforeResult();

            return [new(new ControlResult(ControlStatus.Passed, "Test control passed."))];
        }
    }
}
