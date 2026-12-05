namespace Shuttle.Middleware.Tests;

public interface IExceptionHandlingMiddleware : IMiddleware<object>;

public class ExceptionHandlingMiddleware(ITrace trace) : IExceptionHandlingMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        try
        {
            await next(cancellationToken);
        }
        catch (Exception ex)
        {
            trace.Entries.Add($"handled:{ex.Message}");
        }
    }
}
