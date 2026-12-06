using Shuttle.Contract;

namespace Shuttle.Middleware;

/// <summary>
///     An entry in a middleware definition: either a middleware type that is resolved from the service provider on every
///     invocation (and that is also an anchor), or a middleware instance, such as a delegate middleware added using
///     `MiddlewareDefinition.Add`, that is invoked as is.
/// </summary>
public sealed class MiddlewareDescriptor
{
    private MiddlewareDescriptor(Type middlewareType, object? instance, bool terminal)
    {
        MiddlewareType = Guard.AgainstNull(middlewareType);
        Instance = instance;
        IsTerminal = terminal;
    }

    /// <summary>
    ///     The type of the middleware as it appears in the definition; for an instance, the instance's type.
    /// </summary>
    public Type MiddlewareType { get; }

    /// <summary>
    ///     The middleware instance; `null` when the middleware is resolved from the service provider.
    /// </summary>
    public object? Instance { get; }

    /// <summary>
    ///     Only middleware that are resolved from the service provider are anchors: an instance has no identity that other
    ///     definition actions can refer to.
    /// </summary>
    public bool IsAnchor => Instance == null;

    /// <summary>
    ///     A terminal middleware (see `MiddlewareDefinition.Run`) does not call `next`: it ends the chain and has to be the
    ///     last middleware of its definition.
    /// </summary>
    public bool IsTerminal { get; }

    public static MiddlewareDescriptor ForType(Type middlewareType)
    {
        return new(middlewareType, null, false);
    }

    public static MiddlewareDescriptor ForInstance(object instance)
    {
        return new(Guard.AgainstNull(instance).GetType(), instance, false);
    }

    public static MiddlewareDescriptor ForTerminalInstance(object instance)
    {
        return new(Guard.AgainstNull(instance).GetType(), instance, true);
    }

    public override string ToString()
    {
        return MiddlewareType.FullName ?? MiddlewareType.Name;
    }
}
