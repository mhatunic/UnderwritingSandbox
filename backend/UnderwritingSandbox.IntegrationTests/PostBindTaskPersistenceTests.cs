using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PostBindTaskPersistenceTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task PersistsTwoTaskTypesPerPolicyAndRejectsADuplicateType()
    {
        var issuedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        await using var context = database.CreateContext();

        var submission = new Submission(new Broker("Post-bind broker"), new Insured("Post-bind insured"),
            "Cyber", 200_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 30_000m, 200_000m, 500m);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var request = new BindRequest(quote.Options[0].Id, issuedAt);
        request.StartChecking();
        request.Complete(issuedAt, []);
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();

        var policy = new Policy(request.Id, issuedAt);
        context.Policies.Add(policy);
        await context.SaveChangesAsync();

        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt,
            quote.Options[0].Premium, rationalePremiumThreshold: 25_000m));
        await context.SaveChangesAsync();

        var tasks = await context.PostBindTasks.AsNoTracking().Where(task => task.PolicyId == policy.Id)
            .ToListAsync();
        Assert.Equal(new[] { PostBindTaskType.UploadDocumentation, PostBindTaskType.UnderwritingRationale },
            tasks.Select(task => task.Type).Order());
        Assert.All(tasks, task => Assert.Equal(issuedAt.AddDays(21), task.DueAt));

        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt,
            boundOptionPremium: 0m, rationalePremiumThreshold: 25_000m));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_PostBindTasks_PolicyId_Type", postgres.ConstraintName);
    }

    [Fact]
    public async Task RejectsATaskForAMissingPolicy()
    {
        await using var context = database.CreateContext();
        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(int.MaxValue,
            DateTimeOffset.UnixEpoch, boundOptionPremium: 0m, rationalePremiumThreshold: 25_000m));

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
        Assert.Equal("FK_PostBindTasks_Policies_PolicyId", postgres.ConstraintName);
    }
}
