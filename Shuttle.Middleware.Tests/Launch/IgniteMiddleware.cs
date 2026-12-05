namespace Shuttle.Middleware.Tests;

public interface IIgniteMiddleware : IMiddleware<IVehicleState>;

public class IgniteMiddleware(ITrace trace) : IIgniteMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IVehicleState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add("ignite");

        if (context.State.Cryogenic && !context.State.TanksPressurized)
        {
            throw new InvalidOperationException("Cannot ignite cryogenic fuel in unpressurized tanks.");
        }

        context.State.Ignited = true;

        await next(cancellationToken);
    }
}
