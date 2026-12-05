using Shuttle.Contract;

namespace Shuttle.Middleware;

/// <param name="context">The context of the invocation, shared by all nested middleware.</param>
/// <param name="middlewareType">
///     The type of the middleware as it appears in its definition; for the outermost middleware, the concrete type that
///     is being invoked.
/// </param>
public class MiddlewareEventArgs(IMiddlewareContext context, Type middlewareType)
{
    public IMiddlewareContext Context { get; } = Guard.AgainstNull(context);
    public Type MiddlewareType { get; } = Guard.AgainstNull(middlewareType);
}
