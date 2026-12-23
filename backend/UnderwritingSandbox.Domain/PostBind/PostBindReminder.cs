namespace UnderwritingSandbox.Domain.PostBind;

public sealed class PostBindReminder
{
    public const int FirstReminderDay = 14;
    public const int DueDateReminderDay = 21;

    public int Id { get; private set; }
    public int PostBindTaskId { get; private set; }
    public int ReminderDay { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private PostBindReminder() { }

    public PostBindReminder(int postBindTaskId, int reminderDay, DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(postBindTaskId);
        if (reminderDay is not (FirstReminderDay or DueDateReminderDay))
            throw new ArgumentOutOfRangeException(nameof(reminderDay), "A reminder must be for day 14 or day 21.");

        PostBindTaskId = postBindTaskId;
        ReminderDay = reminderDay;
        CreatedAt = createdAt.ToUniversalTime();
    }
}
