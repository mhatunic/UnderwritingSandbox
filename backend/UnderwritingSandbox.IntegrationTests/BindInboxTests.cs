using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Infrastructure.Quotes;
using UnderwritingSandbox.Infrastructure.Submissions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindInboxTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task RepeatedDeliveryOfSameMessageCreatesOnlyOnePolicy()
    {
        var clock = new TestClock();
        var message = await CreateRequestAsync(clock.GetUtcNow());
        var messageId = $"bind-requested:{message.BindRequestId}";
        var control = new PassingControl();
        // A .NET tick is smaller than PostgreSQL's timestamp precision.
        clock.Advance(TimeSpan.FromTicks(1));

        await DeliverAsync(message, messageId, control, clock);
        await DeliverAsync(message, messageId, control, clock);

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

    [Theory]
    [InlineData(39_000, true)]
    [InlineData(40_000, false)]
    public async Task UsesTheBoundOptionPremiumAndTheConfiguredRationaleThreshold(int threshold, bool expectsRationale)
    {
        var message = await CreateRequestAsync(additionalOptionPremium: 40_000m);
        var options = new BindProcessingOptions { RationalePremiumThreshold = threshold };

        await DeliverAsync(message, message.GetMessageId(), new PassingControl(), options: options);
        await AssertBoundOnceAsync(message.BindRequestId, message.GetMessageId(), expectsRationale);
    }

    [Theory]
    [InlineData("Policies")]
    [InlineData("UnderwritingOutboxMessages")]
    [InlineData("PostBindTasks")]
    public async Task FailedFinalWriteLeavesCheckingAndRedeliveryCanComplete(string table)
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
        var taskCountBefore = await context.PostBindTasks.CountAsync();
        var (addConstraint, dropConstraint) = table switch
        {
            "Policies" => (
                """ALTER TABLE "Policies" ADD CONSTRAINT "TestBlockFinalWrite" CHECK ("BindRequestId" < 0) NOT VALID""",
                """ALTER TABLE "Policies" DROP CONSTRAINT "TestBlockFinalWrite" """),
            "UnderwritingOutboxMessages" => (
                """
                ALTER TABLE "UnderwritingOutboxMessages" ADD CONSTRAINT "TestBlockFinalWrite"
                CHECK ("Payload"->>'eventType' <> 'PolicyBound') NOT VALID
                """,
                """ALTER TABLE "UnderwritingOutboxMessages" DROP CONSTRAINT "TestBlockFinalWrite" """),
            "PostBindTasks" => (
                """ALTER TABLE "PostBindTasks" ADD CONSTRAINT "TestBlockFinalWrite" CHECK ("PolicyId" < 0) NOT VALID""",
                """ALTER TABLE "PostBindTasks" DROP CONSTRAINT "TestBlockFinalWrite" """),
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };
        await context.Database.ExecuteSqlRawAsync(addConstraint);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => DeliverAsync(message, messageId, control));

            var request = await context.BindRequests.AsNoTracking().SingleAsync(row => row.Id == message.BindRequestId);
            Assert.Equal(BindRequestStatus.Checking, request.Status);
            Assert.Null(request.CompletedAt);
            Assert.False(await context.Policies.AnyAsync(policy => policy.BindRequestId == message.BindRequestId));
            Assert.False(await context.InboxMessages.AnyAsync(inbox => inbox.MessageId == messageId));
            Assert.False(await EventsForRequest(context, request.Id).AnyAsync());
            Assert.Equal(taskCountBefore, await context.PostBindTasks.CountAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(dropConstraint);
        }

        await DeliverAsync(message, messageId, control);

        Assert.Equal(2, control.Evaluations);
        await AssertBoundOnceAsync(message.BindRequestId, messageId);
    }

    [Fact]
    public async Task TimeoutSweepRejectsBothActiveStatusesAndKeepsFreshRequests()
    {
        var clock = new TestClock();
        var requested = await CreateRequestAsync(clock.GetUtcNow());
        var checking = await CreateRequestAsync(clock.GetUtcNow());

        await using var context = database.CreateContext();
        var store = new EfBindRequestStore(context, clock, Options.Create(new BindProcessingOptions()));
        var request = await store.FindForUpdateAsync(checking.BindRequestId, CancellationToken.None)
            ?? throw new InvalidOperationException("Test Bind request is missing.");
        request.StartChecking();
        await store.TrySaveCheckingAsync(request, CancellationToken.None);

        clock.Advance(TimeSpan.FromSeconds(60));
        var fresh = await CreateRequestAsync(clock.GetUtcNow());

        Assert.Equal(2, await store.RejectExpiredAsync(CancellationToken.None));
        await AssertTimedOutAsync(requested.BindRequestId);
        await AssertTimedOutAsync(checking.BindRequestId);
        Assert.Equal(BindRequestStatus.Requested,
            (await store.FindAsync(fresh.BindRequestId, CancellationToken.None))?.Status);
    }

    [Fact]
    public async Task ExpiredDeliveryStopsBeforeEvaluatingControls()
    {
        var clock = new TestClock();
        var message = await CreateRequestAsync(clock.GetUtcNow());
        var control = new PassingControl();
        clock.Advance(TimeSpan.FromSeconds(60));

        await DeliverAsync(message, message.GetMessageId(), control, clock);

        Assert.Equal(0, control.Evaluations);
        await AssertTimedOutAsync(message.BindRequestId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PassingControlsAtDeadlineCannotIssuePolicy(bool runTimeoutSweep)
    {
        var clock = new TestClock();
        var message = await CreateRequestAsync(clock.GetUtcNow());
        var rejectedBySweep = 0;
        var control = new PassingControl(beforeResult: async () =>
        {
            clock.Advance(TimeSpan.FromSeconds(60));
            if (runTimeoutSweep)
            {
                await using var context = database.CreateContext();
                var store = new EfBindRequestStore(context, clock, Options.Create(new BindProcessingOptions()));
                rejectedBySweep = await store.RejectExpiredAsync(CancellationToken.None);
            }
        });

        await DeliverAsync(message, message.GetMessageId(), control, clock);

        Assert.Equal(1, control.Evaluations);
        Assert.Equal(runTimeoutSweep ? 1 : 0, rejectedBySweep);
        await AssertTimedOutAsync(message.BindRequestId);
        await using var observer = database.CreateContext();
        Assert.Equal(!runTimeoutSweep,
            await observer.InboxMessages.AnyAsync(row => row.MessageId == message.GetMessageId()));
        Assert.Equal(runTimeoutSweep ? 0 : 1, await EventsForRequest(observer, message.BindRequestId).CountAsync());
    }

    [Fact]
    public async Task RejectedBindRecordsOnlyTheControlsEvaluation()
    {
        var message = await CreateRequestAsync();
        await DeliverAsync(message, message.GetMessageId(), new PassingControl(status: ControlStatus.Failed));

        await using var context = database.CreateContext();
        var request = await context.BindRequests.SingleAsync(row => row.Id == message.BindRequestId);
        Assert.Equal(BindRequestStatus.Rejected, request.Status);
        Assert.False(await context.Policies.AnyAsync(policy => policy.BindRequestId == request.Id));
        var row = await EventsForRequest(context, request.Id).SingleAsync();
        var evaluation = Assert.IsType<UnderwritingEvent<ControlsEvaluatedV1>>(
            JsonSerializer.Deserialize<UnderwritingEvent<ControlsEvaluatedV1>>(row.Payload, JsonSerializerOptions.Web));
        Assert.Equal(UnderwritingEventTypes.ControlsEvaluated, evaluation.EventType);
        Assert.Equal(request.Id, evaluation.Payload.BindRequestId);
        Assert.Equal("Failed", evaluation.Payload.OverallStatus);
        Assert.Equal("Failed", Assert.Single(evaluation.Payload.Checks).Status);
    }

    private async Task AssertTimedOutAsync(int requestId)
    {
        await using var context = database.CreateContext();
        var request = await context.BindRequests.SingleAsync(row => row.Id == requestId);

        Assert.Equal(BindRequestStatus.Rejected, request.Status);
        Assert.Equal(BindRequest.TimeoutReason, Assert.Single(request.RejectionReasons));
        Assert.NotNull(request.CompletedAt);
        Assert.False(await context.Policies.AnyAsync(policy => policy.BindRequestId == requestId));
        Assert.False(await EventsForRequest(context, requestId).AnyAsync(row =>
            EF.Functions.JsonContains(row.Payload, """{"eventType":"PolicyBound"}""")));
    }

    private async Task<BindRequested> CreateRequestAsync(DateTimeOffset? requestedAt = null,
        decimal? additionalOptionPremium = null)
    {
        await using var context = database.CreateContext();
        var submission = new Submission(new Broker("Test broker"), new Insured("Test insured"),
            "Cyber", 200_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 1_000m, 100_000m, 500m);
        var option = additionalOptionPremium is { } premium
            ? quote.AddOption(premium, 100_000m, 500m)
            : quote.Options[0];
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var request = new BindRequest(option.Id, requestedAt ?? TimeProvider.System.GetUtcNow());
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();
        return new BindRequested(request.Id);
    }

    private async Task DeliverAsync(BindRequested message, string messageId, PassingControl control,
        TimeProvider? timeProvider = null, BindProcessingOptions? options = null)
    {
        await using var context = database.CreateContext();
        var clock = timeProvider ?? TimeProvider.System;
        var store = new EfBindRequestStore(context, clock,
            Options.Create(options ?? new BindProcessingOptions()));
        var handler = new ProcessBindRequestHandler(store, new EfQuoteRepository(context, clock),
            new EfSubmissionRepository(context, clock), new ControlsEngine([control], NullLogger<ControlsEngine>.Instance),
            clock, NullLogger<ProcessBindRequestHandler>.Instance);

        await handler.HandleAsync(message, messageId, "EUROPE", CancellationToken.None);
    }

    private async Task AssertBoundOnceAsync(int requestId, string messageId, bool expectsRationale = false)
    {
        await using var context = database.CreateContext();
        var request = await context.BindRequests.SingleAsync(row => row.Id == requestId);
        var policy = Assert.Single(await context.Policies.Where(row => row.BindRequestId == requestId).ToListAsync());
        var inbox = Assert.Single(await context.InboxMessages.Where(row => row.BindRequestId == requestId).ToListAsync());
        var rows = await EventsForRequest(context, requestId).OrderBy(row => row.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        var evaluation = Assert.IsType<UnderwritingEvent<ControlsEvaluatedV1>>(
            JsonSerializer.Deserialize<UnderwritingEvent<ControlsEvaluatedV1>>(rows[0].Payload, JsonSerializerOptions.Web));
        Assert.Equal(UnderwritingEventTypes.ControlsEvaluated, evaluation.EventType);
        Assert.Equal("Passed", evaluation.Payload.OverallStatus);
        var outbox = rows[1];
        var policyBound = Assert.IsType<UnderwritingEvent<PolicyBoundV1>>(
            JsonSerializer.Deserialize<UnderwritingEvent<PolicyBoundV1>>(outbox.Payload, JsonSerializerOptions.Web));
        var quote = await context.Quotes.Include(row => row.Options)
            .SingleAsync(row => row.Options.Any(option => option.Id == request.QuoteOptionId));
        var tasks = await context.PostBindTasks.AsNoTracking().Where(task => task.PolicyId == policy.Id).ToListAsync();

        Assert.Equal(BindRequestStatus.Bound, request.Status);
        Assert.Equal(expectsRationale ? 2 : 1, tasks.Count);
        Assert.Single(tasks, task => task.Type == PostBindTaskType.UploadDocumentation);
        Assert.Equal(expectsRationale, tasks.Any(task => task.Type == PostBindTaskType.UnderwritingRationale));
        Assert.All(tasks, task => Assert.Equal(policy.IssuedAt.AddDays(21), task.DueAt));
        Assert.Equal(messageId, inbox.MessageId);
        Assert.Equal(request.CompletedAt, policy.IssuedAt);
        Assert.Equal(request.CompletedAt, inbox.ProcessedAt);
        Assert.Equal(UnderwritingEventTypes.PolicyBound, policyBound.EventType);
        Assert.Equal(1, policyBound.Version);
        Assert.Equal(outbox.EventId, policyBound.EventId);
        Assert.NotEqual(Guid.Empty, outbox.EventId);
        Assert.Equal(quote.SubmissionId, policyBound.SubmissionId);
        Assert.Equal(policyBound.PartitionKey, outbox.PartitionKey);
        Assert.Equal(policy.IssuedAt, policyBound.OccurredAt);
        Assert.Equal(policyBound.OccurredAt, outbox.OccurredAt);
        Assert.Equal("system:bind-worker", policyBound.ActorId);
        Assert.Equal(new PolicyBoundV1(policy.Id, request.Id, quote.Id, request.QuoteOptionId, "EUROPE", "Cyber",
            quote.Options.Single(option => option.Id == request.QuoteOptionId).Limit), policyBound.Payload);
        Assert.Null(outbox.PublishedAt);
    }

    private static IQueryable<UnderwritingOutboxMessage> EventsForRequest(UnderwritingDbContext context, int requestId)
    {
        var filter = JsonSerializer.Serialize(new { payload = new { bindRequestId = requestId } });
        return context.UnderwritingOutboxMessages.Where(row => EF.Functions.JsonContains(row.Payload, filter));
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }

    private sealed class PassingControl(int requiredEvaluations = 1, Func<Task>? beforeResult = null,
        ControlStatus status = ControlStatus.Passed) : ISubmissionControl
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

            return [new(new ControlResult(status, "Test control result."))];
        }
    }
}
