namespace Shuttle.Middleware.Tests;

public interface IForgetfulMiddleware : IMiddleware<object>;

/// <summary>
///     Neither calls `next` nor aborts the invocation.
/// </summary>
public class ForgetfulMiddleware : IForgetfulMiddleware
{
    public Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
