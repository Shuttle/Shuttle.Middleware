namespace Shuttle.Middleware;

/// <summary>
///     A terminal middleware defined in-line, as a delegate, in a middleware definition (see `MiddlewareDefinition.Run`),
///     much like ASP.NET Core's `app.Run(async context => ...)`.  It has no `next`: it ends the chain, so it has to be the
///     last middleware of its definition.
/// </summary>
/// <remarks>
///     <para>
///         Ending the chain is not aborting the invocation: `InvokeAsync` returns `true`, and when the terminal middleware is
///         part of a nested composite middleware, the outer chain continues.  Call `context.Abort()` to stop the invocation.
///     </para>
///     <para>
///         A terminal delegate middleware is not an anchor; in middleware events its `MiddlewareType` is
///         `TerminalDelegateMiddleware{TState}`.
///     </para>
/// </remarks>
public sealed class TerminalDelegateMiddleware<TState>(Func<IMiddlewareContext<TState>, CancellationToken, Task> middleware) : IMiddleware<TState> where TState : class
{
    public Task InvokeAsync(IMiddlewareContext<TState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        return middleware(context, cancellationToken);
    }
}
