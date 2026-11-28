using CleanApi.Domain.Common;

namespace CleanApi.Application.Abstractions.Messaging;

/// <summary>
/// Runs a handler inside its <see cref="IPipelineBehavior{TRequest,TResponse}"/>s.
/// The first registered behavior is the outermost.
/// </summary>
internal static class HandlerPipeline
{
    public static Task<TResponse> Run<TRequest, TResponse>(
        TRequest request,
        IRequestHandler<TRequest, TResponse> handler,
        IEnumerable<IPipelineBehavior<TRequest, TResponse>> behaviors,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(request);

        RequestHandlerDelegate<TResponse> pipeline = ct => handler.Handle(request, ct);

        // Wrap from the innermost behavior outwards so the first registered behavior runs first.
        foreach (var behavior in behaviors.Reverse())
        {
            var next = pipeline;
            pipeline = ct => behavior.Handle(request, next, ct);
        }

        return pipeline(cancellationToken);
    }
}

// Decorators registered for the handler interfaces (see DependencyInjection.AddRequestHandlers), so a handler
// injected anywhere, such as a controller action, always runs through the pipeline behaviors.

internal sealed class CommandHandlerPipeline<TCommand>(
    ICommandHandler<TCommand> inner,
    IEnumerable<IPipelineBehavior<TCommand, Result>> behaviors) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public Task<Result> Handle(TCommand request, CancellationToken cancellationToken) =>
        HandlerPipeline.Run(request, inner, behaviors, cancellationToken);
}

internal sealed class CommandHandlerPipeline<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IEnumerable<IPipelineBehavior<TCommand, Result<TResponse>>> behaviors) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public Task<Result<TResponse>> Handle(TCommand request, CancellationToken cancellationToken) =>
        HandlerPipeline.Run(request, inner, behaviors, cancellationToken);
}

internal sealed class QueryHandlerPipeline<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner,
    IEnumerable<IPipelineBehavior<TQuery, Result<TResponse>>> behaviors) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public Task<Result<TResponse>> Handle(TQuery request, CancellationToken cancellationToken) =>
        HandlerPipeline.Run(request, inner, behaviors, cancellationToken);
}
