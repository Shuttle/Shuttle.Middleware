namespace Shuttle.Middleware.Tests;

public interface IFailingMiddleware : IMiddleware<object>;

public class FailingMiddleware : IFailingMiddleware
{
    public Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        throw new ApplicationException("failing-middleware");
    }
}
