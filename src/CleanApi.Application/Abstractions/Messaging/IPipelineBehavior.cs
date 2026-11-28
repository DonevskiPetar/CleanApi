namespace CleanApi.Application.Abstractions.Messaging;

/// <summary>
/// The rest of the pipeline. Takes the token explicitly so a behavior can run it with a different one
/// (e.g. the caching behavior, whose shared cache fill must not be cancelled by one of several waiting callers).
/// </summary>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken);

/// <summary>
/// Cross-cutting logic that wraps every handler (logging, validation, transactions, caching...).
/// Behaviors run in the order they are registered; the first registered is the outermost.
/// Pass a token to <c>next</c>: normally the one the behavior received.
/// </summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
