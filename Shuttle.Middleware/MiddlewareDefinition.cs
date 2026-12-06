using Shuttle.Contract;

namespace Shuttle.Middleware;

/// <summary>
///     The ordered list of middleware of a composite middleware.  Each middleware type is also the anchor used to insert other
///     middleware relative to it, so a middleware type may only appear once per definition.  A class that should take part
///     at more than one point is registered under a separate interface for each point.
/// </summary>
/// <remarks>
///     <para>
///         Middleware may also be defined in-line as delegates (`Add`, `InsertBefore` or `InsertAfter` with a delegate),
///         in the same way as ASP.NET Core's `app.Use(async (context, next) => ...)`.  The type argument of a delegate
///         overload is the state that the delegate requires, whereas that of a type overload is the middleware (or anchor)
///         type.  A delegate middleware is not an
///         anchor: it cannot be referred to by other definition actions, and it may be added any number of times.  A
///         terminal delegate (`Run`), like ASP.NET Core's `app.Run(async context => ...)`, has no `next` and has to be the
///         last middleware of the definition.
///     </para>
///     <para>
///         Definitions are named options keyed by the composite middleware type.  The base definition (`AddMiddleware`) is
///         applied using `Configure` and all modifications (`ConfigureMiddleware`) using `PostConfigure`, so modifications
///         always see the base definition, regardless of registration order.  Modifications are applied in registration order.
///     </para>
/// </remarks>
public class MiddlewareDefinition
{
    private readonly List<string> _failures = [];
    private readonly List<MiddlewareDescriptor> _middleware = [];

    public string MiddlewareName { get; private set; } = string.Empty;

    /// <summary>
    ///     The composite middleware type that the definition belongs to; `null` when the definition has been neither added nor
    ///     configured.
    /// </summary>
    public Type? MiddlewareType { get; private set; }

    public IReadOnlyList<MiddlewareDescriptor> Middleware => _middleware.AsReadOnly();

    /// <summary>
    ///     The errors raised by the `AddMiddleware` / `ConfigureMiddleware` actions, e.g. a missing anchor.  These are
    ///     reported, along with all other definition errors, by the definition's validation.
    /// </summary>
    public IReadOnlyList<string> Failures => _failures.AsReadOnly();

    public static string GetName(Type compositeType)
    {
        return Guard.AgainstNull(compositeType).FullName ?? compositeType.Name;
    }

    public bool Contains<TMiddleware>() where TMiddleware : class
    {
        return Contains(typeof(TMiddleware));
    }

    public bool Contains(Type middlewareType)
    {
        Guard.AgainstNull(middlewareType);

        return _middleware.Any(item => item.IsAnchor && item.MiddlewareType == middlewareType);
    }

    public MiddlewareDefinition Add<TMiddleware>() where TMiddleware : class
    {
        return Add(typeof(TMiddleware));
    }

    public MiddlewareDefinition Add(Type middlewareType)
    {
        GuardAgainstAdded(middlewareType);

        _middleware.Add(MiddlewareDescriptor.ForType(middlewareType));

        return this;
    }

    /// <summary>
    ///     Appends a middleware delegate that works against any state, defined in-line.
    /// </summary>
    public MiddlewareDefinition Add(Func<IMiddlewareContext<object>, MiddlewareDelegate, CancellationToken, Task> middleware)
    {
        return Add<object>(middleware);
    }

    /// <summary>
    ///     Appends a middleware delegate, defined in-line, that requires the given state (or a capability interface that the
    ///     composite middleware's state implements).  `TState` is the state type, not a middleware type.
    /// </summary>
    public MiddlewareDefinition Add<TState>(Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TState : class
    {
        _middleware.Add(CreateDescriptor(middleware));

        return this;
    }

    /// <summary>
    ///     Appends a terminal middleware delegate that works against any state, defined in-line.  It has no `next`, so it has
    ///     to be the last middleware of the definition.
    /// </summary>
    public MiddlewareDefinition Run(Func<IMiddlewareContext<object>, CancellationToken, Task> middleware)
    {
        return Run<object>(middleware);
    }

    /// <summary>
    ///     Appends a terminal middleware delegate, defined in-line, that requires the given state (or a capability interface
    ///     that the composite middleware's state implements).  It has no `next`, so it has to be the last middleware of the
    ///     definition.
    /// </summary>
    public MiddlewareDefinition Run<TState>(Func<IMiddlewareContext<TState>, CancellationToken, Task> middleware) where TState : class
    {
        _middleware.Add(MiddlewareDescriptor.ForTerminalInstance(new TerminalDelegateMiddleware<TState>(Guard.AgainstNull(middleware))));

        return this;
    }

    public MiddlewareDefinition InsertBefore<TAnchor, TMiddleware>() where TAnchor : class where TMiddleware : class
    {
        return InsertBefore(typeof(TAnchor), typeof(TMiddleware));
    }

    public MiddlewareDefinition InsertBefore(Type anchorType, Type middlewareType)
    {
        var index = IndexOf(anchorType);

        GuardAgainstAdded(middlewareType);

        _middleware.Insert(index, MiddlewareDescriptor.ForType(middlewareType));

        return this;
    }

    /// <summary>
    ///     Inserts a middleware delegate that works against any state, defined in-line, immediately before the anchor.
    /// </summary>
    public MiddlewareDefinition InsertBefore<TAnchor>(Func<IMiddlewareContext<object>, MiddlewareDelegate, CancellationToken, Task> middleware) where TAnchor : class
    {
        return InsertBefore<object>(typeof(TAnchor), middleware);
    }

    /// <summary>
    ///     Inserts a middleware delegate, defined in-line, that requires the given state immediately before the anchor.
    ///     `TState` is the state type, not a middleware type.
    /// </summary>
    public MiddlewareDefinition InsertBefore<TAnchor, TState>(Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TAnchor : class where TState : class
    {
        return InsertBefore(typeof(TAnchor), middleware);
    }

    public MiddlewareDefinition InsertBefore<TState>(Type anchorType, Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TState : class
    {
        var index = IndexOf(anchorType);

        _middleware.Insert(index, CreateDescriptor(middleware));

        return this;
    }

    public MiddlewareDefinition InsertAfter<TAnchor, TMiddleware>() where TAnchor : class where TMiddleware : class
    {
        return InsertAfter(typeof(TAnchor), typeof(TMiddleware));
    }

    public MiddlewareDefinition InsertAfter(Type anchorType, Type middlewareType)
    {
        var index = IndexOf(anchorType);

        GuardAgainstAdded(middlewareType);

        _middleware.Insert(index + 1, MiddlewareDescriptor.ForType(middlewareType));

        return this;
    }

    /// <summary>
    ///     Inserts a middleware delegate that works against any state, defined in-line, immediately after the anchor.
    /// </summary>
    public MiddlewareDefinition InsertAfter<TAnchor>(Func<IMiddlewareContext<object>, MiddlewareDelegate, CancellationToken, Task> middleware) where TAnchor : class
    {
        return InsertAfter<object>(typeof(TAnchor), middleware);
    }

    /// <summary>
    ///     Inserts a middleware delegate, defined in-line, that requires the given state immediately after the anchor.
    ///     `TState` is the state type, not a middleware type.
    /// </summary>
    public MiddlewareDefinition InsertAfter<TAnchor, TState>(Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TAnchor : class where TState : class
    {
        return InsertAfter(typeof(TAnchor), middleware);
    }

    public MiddlewareDefinition InsertAfter<TState>(Type anchorType, Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TState : class
    {
        var index = IndexOf(anchorType);

        _middleware.Insert(index + 1, CreateDescriptor(middleware));

        return this;
    }

    public MiddlewareDefinition Replace<TExisting, TReplacement>() where TExisting : class where TReplacement : class
    {
        return Replace(typeof(TExisting), typeof(TReplacement));
    }

    public MiddlewareDefinition Replace(Type existingType, Type replacementType)
    {
        var index = IndexOf(existingType);

        GuardAgainstAdded(replacementType);

        _middleware[index] = MiddlewareDescriptor.ForType(replacementType);

        return this;
    }

    public MiddlewareDefinition Remove<TMiddleware>() where TMiddleware : class
    {
        return Remove(typeof(TMiddleware));
    }

    public MiddlewareDefinition Remove(Type middlewareType)
    {
        _middleware.RemoveAt(IndexOf(middlewareType));

        return this;
    }

    /// <summary>
    ///     Applies a definition action for the given composite middleware type, recording a failure rather than throwing, so that all
    ///     definition errors may be reported together when the definition is validated.
    /// </summary>
    internal void Apply(Type compositeType, Action<MiddlewareDefinition> action)
    {
        MiddlewareType = Guard.AgainstNull(compositeType);
        MiddlewareName = GetName(compositeType);

        try
        {
            Guard.AgainstNull(action)(this);
        }
        catch (Exception ex)
        {
            _failures.Add(ex.Message);
        }
    }

    private static MiddlewareDescriptor CreateDescriptor<TState>(Func<IMiddlewareContext<TState>, MiddlewareDelegate, CancellationToken, Task> middleware) where TState : class
    {
        return MiddlewareDescriptor.ForInstance(new DelegateMiddleware<TState>(Guard.AgainstNull(middleware)));
    }

    private void GuardAgainstAdded(Type middlewareType)
    {
        if (Contains(middlewareType))
        {
            throw new InvalidOperationException(string.Format(Resources.MiddlewareAlreadyAddedException, middlewareType.FullName, MiddlewareName));
        }
    }

    private int IndexOf(Type middlewareType)
    {
        Guard.AgainstNull(middlewareType);

        var index = _middleware.FindIndex(item => item.IsAnchor && item.MiddlewareType == middlewareType);

        return index < 0
            ? throw new InvalidOperationException(string.Format(Resources.MiddlewareNotAddedException, middlewareType.FullName, MiddlewareName))
            : index;
    }
}
