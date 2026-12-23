namespace UnderwritingSandbox.Application.PostBind;

public interface IPostBindReminderStore
{
    Task<int> CreateDueAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
