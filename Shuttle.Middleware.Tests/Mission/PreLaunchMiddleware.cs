namespace Shuttle.Middleware.Tests;

/// <summary>
///     The pre-launch stage: a composite middleware is nested by adding its interface to the definition of another composite
///     middleware.  Defined over a capability interface, so it may be nested in any one whose state implements
///     `IVehicleState`.
/// </summary>
public interface IPreLaunchMiddleware : IMiddleware<IVehicleState>;

public class PreLaunchMiddleware(IServiceProvider serviceProvider) : Middleware<IVehicleState>(serviceProvider), IPreLaunchMiddleware;
