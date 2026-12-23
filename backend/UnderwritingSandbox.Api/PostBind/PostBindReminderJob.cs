using Quartz;
using UnderwritingSandbox.Application.PostBind;

namespace UnderwritingSandbox.Api.PostBind;

[DisallowConcurrentExecution]
internal sealed class PostBindReminderJob(IPostBindReminderStore reminders, TimeProvider timeProvider,
    ILogger<PostBindReminderJob> logger) : IJob
{
    internal static readonly JobKey Key = new("post-bind-reminders");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        var created = await reminders.CreateDueAsync(timeProvider.GetUtcNow(), cancellationToken);
        logger.LogInformation("Post-bind reminder job created {ReminderCount} reminders.", created);
    }
}
