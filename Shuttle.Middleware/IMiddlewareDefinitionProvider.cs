namespace Shuttle.Middleware;

public interface IMiddlewareDefinitionProvider
{
    /// <summary>
    ///     Returns the validated, ordered middleware of the given composite middleware type.  The result is built once per definition
    ///     type and cached.
    /// </summary>
    IReadOnlyList<MiddlewareDescriptor> GetMiddleware(Type compositeType);
}
