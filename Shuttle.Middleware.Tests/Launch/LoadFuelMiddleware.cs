namespace Shuttle.Middleware.Tests;

public interface ILoadFuelMiddleware : IMiddleware<IVehicleState>;

public class LoadFuelMiddleware(ITrace trace) : ILoadFuelMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IVehicleState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add("load-fuel");

        context.State.Fuelled = true;

        await next(cancellationToken);
    }
}
