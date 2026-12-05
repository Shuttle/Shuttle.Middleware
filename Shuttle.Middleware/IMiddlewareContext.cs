using Microsoft.AspNetCore.Http.Features;

namespace Shuttle.Middleware;

public interface IMiddlewareContext
{
    /// <summary>
    ///     The type of the outermost middleware that is being invoked.  Nested middleware share this context.
    /// </summary>
    Type MiddlewareType { get; }

    object State { get; }

    /// <summary>
    ///     Data that is not part of the state, such as data added by extensions, keyed by type; the same
    ///     `IFeatureCollection` (`Microsoft.Extensions.Features`) that ASP.NET Core exposes as `HttpContext.Features`.
    ///     Every invocation starts with an empty collection.
    /// </summary>
    IFeatureCollection Features { get; }

    IServiceProvider ServiceProvider { get; }

    bool Aborted { get; }

    /// <summary>
    ///     Stops the invocation: a middleware that aborts does not call `next`, and no further middleware are started.
    ///     Middleware that are wrapping the aborting middleware continue once their call to `next` returns.
    /// </summary>
    void Abort();
}

/// <summary>
///     The context of a single invocation.  `TState` is covariant so that a middleware written against a capability
///     interface (e.g. `ITransportMessageState`) may be used in any middleware whose state implements it.
/// </summary>
public interface IMiddlewareContext<out TState> : IMiddlewareContext where TState : class
{
    new TState State { get; }
}
