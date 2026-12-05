using Shuttle.Contract;

namespace Shuttle.Middleware;

/// <summary>
///     The ordered list of middleware types of a composite middleware.  Each middleware type is also the anchor used to insert other
///     middleware relative to it, so a middleware type may only appear once per definition.  A class that should take part
///     at more than one point is registered under a separate interface for each point.
/// </summary>
/// <remarks>
///     Definitions are named options keyed by the composite middleware type.  The base definition (`AddMiddleware`) is applied using
///     `Configure` and all modifications (`ConfigureMiddleware`) using `PostConfigure`, so modifications always see the
///     base definition, regardless of registration order.  Modifications are applied in registration order.
/// </remarks>
public class MiddlewareDefinition
{
    private readonly List<string> _failures = [];
    private readonly List<Type> _middleware = [];

    public string MiddlewareName { get; private set; } = string.Empty;

    /// <summary>
    ///     The composite middleware type that the definition belongs to; `null` when the definition has been neither added nor
    ///     configured.
    /// </summary>
    public Type? MiddlewareType { get; private set; }

    public IReadOnlyList<Type> Middleware => _middleware.AsReadOnly();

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
        return _middleware.Contains(Guard.AgainstNull(middlewareType));
    }

    public MiddlewareDefinition Add<TMiddleware>() where TMiddleware : class
    {
        return Add(typeof(TMiddleware));
    }

    public MiddlewareDefinition Add(Type middlewareType)
    {
        GuardAgainstAdded(middlewareType);

        _middleware.Add(middlewareType);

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

        _middleware.Insert(index, middlewareType);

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

        _middleware.Insert(index + 1, middlewareType);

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

        _middleware[index] = replacementType;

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

    private void GuardAgainstAdded(Type middlewareType)
    {
        if (_middleware.Contains(Guard.AgainstNull(middlewareType)))
        {
            throw new InvalidOperationException(string.Format(Resources.MiddlewareAlreadyAddedException, middlewareType.FullName, MiddlewareName));
        }
    }

    private int IndexOf(Type middlewareType)
    {
        var index = _middleware.IndexOf(Guard.AgainstNull(middlewareType));

        return index < 0
            ? throw new InvalidOperationException(string.Format(Resources.MiddlewareNotAddedException, middlewareType.FullName, MiddlewareName))
            : index;
    }
}
