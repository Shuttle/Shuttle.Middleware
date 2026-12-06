namespace Shuttle.Middleware;

/// <summary>
///     A middleware defined in-line, as a delegate, in a middleware definition (see `MiddlewareDefinition.Use`), much like
///     ASP.NET Core's `app.Use(async (context, next) => ...)`.  It follows the same rules as any other middleware: it has to
///     either call `next` or call `context.Abort()`.
/// </summary>
/// <remarks>
///     A delegate middleware has no type of its own, so it cannot be used as an anchor; in middleware events its
///     `MiddlewareType` is `DelegateMiddleware{TState}`.
/// </remarks>
public sealed class DelegateMiddleware<TState>(Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) : IMiddleware<TState> where TState : class
{
    public Task InvokeAsync(IMiddlewareContext<TState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        return middleware(context, next, cancellationToken);
    }
}
