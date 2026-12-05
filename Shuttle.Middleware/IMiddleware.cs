namespace Shuttle.Middleware;

/// <summary>
///     A link in a chain.  A middleware wraps everything downstream of it: it does its work, calls `next` to
///     invoke the remainder of the chain, and may do more work once `next` returns.
/// </summary>
/// <remarks>
///     <para>
///         Since all downstream middleware are invoked inside the call to `next`, ambient context (`TransactionScope` with
///         `TransactionScopeAsyncFlowOption.Enabled`, `Activity`, logging scopes, any `AsyncLocal`) established before
///         calling `next` is visible to all of them, and a `using` around `next` disposes it once they have completed,
///         even when one of them fails.
///     </para>
///     <para>
///         A middleware has to either call `next` or call `context.Abort()` to stop the invocation; returning without doing
///         either is treated as an error, since it would otherwise silently skip the remainder of the chain.
///     </para>
/// </remarks>
public interface IMiddleware<in TState> where TState : class
{
    Task InvokeAsync(IMiddlewareContext<TState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default);
}
