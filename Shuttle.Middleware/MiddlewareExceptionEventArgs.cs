using Shuttle.Contract;

namespace Shuttle.Middleware;

public class MiddlewareExceptionEventArgs(IMiddlewareContext context, Type middlewareType, Exception exception) : MiddlewareEventArgs(context, middlewareType)
{
    public Exception Exception { get; } = Guard.AgainstNull(exception);
}
