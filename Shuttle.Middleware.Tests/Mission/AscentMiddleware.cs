namespace Shuttle.Middleware.Tests;

/// <summary>
///     The ascent stage.
/// </summary>
public interface IAscentMiddleware : IMiddleware<IVehicleState>;

public class AscentMiddleware(IServiceProvider serviceProvider) : Middleware<IVehicleState>(serviceProvider), IAscentMiddleware;
