using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.PostBind;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.PostBind;

public sealed class EfPostBindReminderStore(UnderwritingDbContext context) : IPostBindReminderStore
{
    public Task<int> CreateDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var utcNow = now.ToUniversalTime();
        var nextUtcDay = new DateTimeOffset(utcNow.UtcDateTime.Date.AddDays(1), TimeSpan.Zero);
        var firstReminderDueBefore = nextUtcDay.AddDays(
            PostBindReminder.DueDateReminderDay - PostBindReminder.FirstReminderDay);

        return context.Database.ExecuteSqlInterpolatedAsync($"""
            WITH milestones ("ReminderDay", "DueBefore") AS (
                VALUES ({PostBindReminder.FirstReminderDay}, {firstReminderDueBefore}),
                       ({PostBindReminder.DueDateReminderDay}, {nextUtcDay})
            ), due_reminders AS (
                SELECT task."Id", milestone."ReminderDay"
                FROM "PostBindTasks" AS task
                JOIN milestones AS milestone ON task."DueAt" < milestone."DueBefore"
                WHERE task."CompletedAt" IS NULL
                  AND NOT EXISTS (
                    SELECT 1
                    FROM "PostBindReminders" AS reminder
                    WHERE reminder."PostBindTaskId" = task."Id"
                      AND reminder."ReminderDay" = milestone."ReminderDay"
                  )
                ORDER BY task."Id"
                FOR NO KEY UPDATE OF task
            )
            INSERT INTO "PostBindReminders" ("PostBindTaskId", "ReminderDay", "CreatedAt")
            SELECT "Id", "ReminderDay", {utcNow} FROM due_reminders
            ON CONFLICT ("PostBindTaskId", "ReminderDay") DO NOTHING
            """, cancellationToken);
    }
}
