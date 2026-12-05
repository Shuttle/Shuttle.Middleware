namespace Shuttle.Middleware.Tests;

public interface IPressurizeTanksMiddleware : IMiddleware<IVehicleState>;

/// <summary>
///     Not part of the base definition: inserted after `LoadFuel` for vehicles that use cryogenic fuel.
/// </summary>
public class PressurizeTanksMiddleware(ITrace trace) : IPressurizeTanksMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IVehicleState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add("pressurize-tanks");

        context.State.TanksPressurized = true;

        await next(cancellationToken);
    }
}
