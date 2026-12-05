namespace Shuttle.Middleware.Tests;

/// <summary>
///     A flat composite middleware: `CheckWeather → LoadFuel → Ignite → DeployPayload`.
/// </summary>
public interface ILaunchMiddleware : IMiddleware<LaunchState>
{
    Task<bool> InvokeAsync(LaunchState state, CancellationToken cancellationToken = default);
}

public class LaunchMiddleware(IServiceProvider serviceProvider) : Middleware<LaunchState>(serviceProvider), ILaunchMiddleware;
