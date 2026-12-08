namespace UnderwritingSandbox.Application.Binds;

public sealed record BindRequested(int BindRequestId);

public interface IBindRequestedPublisher
{
    Task<bool> TryPublishAsync(BindRequested message, CancellationToken cancellationToken);
}
