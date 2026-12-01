namespace UnderwritingSandbox.Application.Messaging;

public delegate Task<TResult> RequestContinuation<TResult>();

public interface IRequestHandler<in TRequest, TResult>
{
    Task<TResult> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

public interface IPipelineBehavior<in TRequest, TResult>
{
    Task<TResult> HandleAsync(TRequest request, RequestContinuation<TResult> next,
        CancellationToken cancellationToken);
}

public sealed class Mediator<TRequest, TResult>(
    IRequestHandler<TRequest, TResult> handler,
    IEnumerable<IPipelineBehavior<TRequest, TResult>> behaviors)
{
    public Task<TResult> SendAsync(TRequest request, CancellationToken cancellationToken)
    {
        RequestContinuation<TResult> next = () => handler.HandleAsync(request, cancellationToken);

        foreach (var behavior in behaviors.Reverse())
        {
            var inner = next;
            next = () => behavior.HandleAsync(request, inner, cancellationToken);
        }

        return next();
    }
}
