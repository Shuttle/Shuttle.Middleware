namespace Shuttle.Middleware.Tests;

public class UnrelatedState;

public interface IIncompatibleMiddleware : IMiddleware<UnrelatedState>;

public class IncompatibleMiddleware : IIncompatibleMiddleware
{
    public Task InvokeAsync(IMiddlewareContext<UnrelatedState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        return next(cancellationToken);
    }
}
