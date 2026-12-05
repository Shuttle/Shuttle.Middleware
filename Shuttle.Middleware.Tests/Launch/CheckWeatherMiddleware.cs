namespace Shuttle.Middleware.Tests;

public interface ICheckWeatherMiddleware : IMiddleware<IVehicleState>;

/// <summary>
///     Scrubs the launch (aborts) when the weather is not clear.
/// </summary>
public class CheckWeatherMiddleware(ITrace trace) : ICheckWeatherMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IVehicleState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add("check-weather");

        if (!context.State.WeatherClear)
        {
            context.Abort();

            return;
        }

        await next(cancellationToken);
    }
}
