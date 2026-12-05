namespace Shuttle.Middleware.Tests;

/// <summary>
///     The orbit stage.
/// </summary>
public interface IOrbitMiddleware : IMiddleware<IPayloadState>;

public class OrbitMiddleware(IServiceProvider serviceProvider) : Middleware<IPayloadState>(serviceProvider), IOrbitMiddleware;
