using Shuttle.Extensions.Options;

namespace Shuttle.Middleware;

/// <summary>
///     Lifecycle events raised for every middleware invocation, including the outermost middleware that is invoked;
///     intended for observability (logging, metrics, tracing) without having to change any middleware.
/// </summary>
/// <remarks>
///     A middleware spans everything downstream of it, so its `MiddlewareCompleted` (or `MiddlewareFailed`) is raised only
///     once the middleware that it wraps have returned.  An exception that is not handled is reported by `MiddlewareFailed`
///     for the middleware that threw it and for each middleware that it passed through, up to the outermost middleware.
/// </remarks>
public class MiddlewareOptions
{
    public AsyncEvent<MiddlewareEventArgs> MiddlewareStarting { get; set; } = new();
    public AsyncEvent<MiddlewareEventArgs> MiddlewareCompleted { get; set; } = new();

    /// <summary>
    ///     Raised, in place of `MiddlewareCompleted`, for the outermost middleware when the invocation was aborted.
    /// </summary>
    public AsyncEvent<MiddlewareEventArgs> MiddlewareAborted { get; set; } = new();

    public AsyncEvent<MiddlewareExceptionEventArgs> MiddlewareFailed { get; set; } = new();
}
