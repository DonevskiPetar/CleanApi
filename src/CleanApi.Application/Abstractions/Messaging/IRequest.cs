using CleanApi.Domain.Common;

namespace CleanApi.Application.Abstractions.Messaging;

/// <summary>Marker for anything a handler can handle; handlers run it through the pipeline behaviors.</summary>
public interface IRequest<TResponse>;

/// <summary>
/// The write side: a request that changes state. Command handlers load aggregates through repositories and
/// commit with the unit of work. Returns no value; read the new state with a query.
/// </summary>
public interface ICommand : IRequest<Result>;

/// <summary>
/// A command that returns a value. Keep it to what the caller cannot know beforehand, such as the id of
/// a created aggregate; never return a read model from a command.
/// </summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

/// <summary>
/// The read side: a request that only reads state. Query handlers query <c>IReadDbContext</c> and project
/// straight into DTOs (no tracking, no aggregates); they never change anything.
/// </summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
