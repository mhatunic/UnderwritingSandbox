using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Infrastructure.Audit;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class AuditEntryStoreTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task AppendsTheOriginalControlEvidenceAndDoesNotOverwriteItOnRedelivery()
    {
        await using var context = database.CreateContext();
        var store = new EfAuditEntryStore(context);
        var report = new ControlsEvaluatedV1("Bind", 41, 73, 91, "Failed",
            [new ControlOutcomeV1("SANCTIONS_SCREENING", "Failed", "Party O'Neil needs a sanctions review.", null)]);
        var @event = CreateEvent(report);

        Assert.True(await store.TryAppendAsync(@event, CancellationToken.None));
        var redelivery = @event with
        {
            ActorId = "system:other-worker",
            Payload = JsonSerializer.SerializeToElement(report with { OverallStatus = "Passed" }, JsonSerializerOptions.Web)
        };
        Assert.False(await store.TryAppendAsync(redelivery, CancellationToken.None));

        var entry = await context.AuditEntries.AsNoTracking().SingleAsync(row => row.EventId == @event.EventId);
        Assert.Equal(@event.SubmissionId, entry.SubmissionId);
        Assert.Equal(@event.EventType, entry.EventType);
        Assert.Equal(@event.Version, entry.Version);
        Assert.Equal(@event.ActorId, entry.ActorId);
        Assert.Equal(@event.OccurredAt, entry.OccurredAt);
        var storedReport = Assert.IsType<ControlsEvaluatedV1>(
            entry.Payload.Deserialize<ControlsEvaluatedV1>(JsonSerializerOptions.Web));
        Assert.Equal(report.OverallStatus, storedReport.OverallStatus);
        Assert.Equal(report.BindRequestId, storedReport.BindRequestId);
        Assert.Equal(Assert.Single(report.Checks), Assert.Single(storedReport.Checks));
    }

    [Fact]
    public async Task ConcurrentDeliveriesOfOneEventAppendOnlyOneRow()
    {
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var @event = CreateEvent(new ControlsEvaluatedV1("Quote", null, null, null, "Failed", []));

        var results = await Task.WhenAll(
            new EfAuditEntryStore(first).TryAppendAsync(@event, CancellationToken.None),
            new EfAuditEntryStore(second).TryAppendAsync(@event, CancellationToken.None));

        Assert.Single(results, inserted => inserted);
        Assert.Equal(1, await first.AuditEntries.CountAsync(row => row.EventId == @event.EventId));
    }

    private static UnderwritingEvent<JsonElement> CreateEvent(ControlsEvaluatedV1 payload) => new(
        Guid.NewGuid(), UnderwritingEventTypes.ControlsEvaluated, 17,
        new DateTimeOffset(2026, 12, 16, 12, 5, 0, TimeSpan.Zero).AddTicks(1_230),
        "system:bind-worker", JsonSerializer.SerializeToElement(payload, JsonSerializerOptions.Web));
}
