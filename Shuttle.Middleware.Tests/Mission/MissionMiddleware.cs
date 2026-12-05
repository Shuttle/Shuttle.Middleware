namespace Shuttle.Middleware.Tests;

/// <summary>
///     The outer composite middleware: `PreLaunchMiddleware → AscentMiddleware → OrbitMiddleware`.
/// </summary>
public interface IMissionMiddleware : IMiddleware<LaunchState>
{
    Task<bool> InvokeAsync(LaunchState state, CancellationToken cancellationToken = default);
}

public class MissionMiddleware(IServiceProvider serviceProvider) : Middleware<LaunchState>(serviceProvider), IMissionMiddleware;
