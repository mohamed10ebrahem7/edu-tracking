using MediatR;

namespace EduTracking.Application.Common.Messaging;

/// <summary>
/// A request that changes state (creates, updates, deletes, approves...). Sent with
/// <see cref="ISender"/>; exactly one <see cref="ICommandHandler{TCommand,TResult}"/> handles it.
/// </summary>
public interface ICommand<out TResult> : IRequest<TResult>;

/// <summary>A command with nothing to return.</summary>
public interface ICommand : IRequest;

/// <summary>
/// A request that only reads: it builds a page or a list and must not save anything.
/// The architecture tests check that query handlers never call SaveChanges.
/// </summary>
public interface IQuery<out TResult> : IRequest<TResult>;

public interface ICommandHandler<in TCommand, TResult> : IRequestHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>;

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand>
    where TCommand : ICommand;

public interface IQueryHandler<in TQuery, TResult> : IRequestHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>;
