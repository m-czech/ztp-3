using MediatR;

namespace BuildingBlocks.Application;

// CQRS building blocks.
// Every use case that changes state is a COMMAND, every use case that only reads is a QUERY.
// Both are dispatched through MediatR (mediator pattern), so the API layer never talks to handlers directly
// and cross-cutting concerns (e.g. optimistic-concurrency retries) can be attached as pipeline behaviors.

/// <summary>Marker shared by all commands, used by pipeline behaviors that should only wrap state changes.</summary>
public interface ICommandBase;

public interface ICommand : IRequest, ICommandBase;

public interface ICommand<out TResult> : IRequest<TResult>, ICommandBase;

public interface IQuery<out TResult> : IRequest<TResult>;

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResult> : IRequestHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>;

public interface IQueryHandler<in TQuery, TResult> : IRequestHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>;
