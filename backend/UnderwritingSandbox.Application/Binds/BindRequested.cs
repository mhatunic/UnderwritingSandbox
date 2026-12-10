namespace UnderwritingSandbox.Application.Binds;

public sealed record BindRequested(int BindRequestId)
{
    public string GetMessageId() => $"bind-requested:{BindRequestId}";
}

public interface IBindRequestedPublisher
{
    Task<bool> TryPublishAsync(BindRequested message, CancellationToken cancellationToken);
}
