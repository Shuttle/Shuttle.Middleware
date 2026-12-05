using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shuttle.Contract;

namespace Shuttle.Middleware;

public class MiddlewareBuilder(IServiceCollection services)
{
    private static readonly Type MiddlewareGenericType = typeof(IMiddleware<>);
    private static readonly Type CompositeGenericType = typeof(Middleware<>);

    public IServiceCollection Services { get; } = Guard.AgainstNull(services);

    /// <summary>
    ///     Registers the composite middleware (scoped, along with its `I{Name}` interface when there is one) and its base definition.
    /// </summary>
    public MiddlewareBuilder AddMiddleware<TMiddleware>(Action<MiddlewareDefinition> define) where TMiddleware : class
    {
        Guard.AgainstNull(define);

        var compositeType = typeof(TMiddleware);
        var interfaceType = compositeType.GetInterfaces().FirstOrDefault(item => item.Name.Equals($"I{compositeType.Name}"));

        Services.TryAddScoped(compositeType);

        if (interfaceType != null)
        {
            Services.TryAddScoped(interfaceType, serviceProvider => serviceProvider.GetRequiredService(compositeType));
        }

        Services.AddMiddlewareDefinitionOptions(compositeType)
            .Configure(definition => definition.Apply(compositeType, define));

        return this;
    }

    /// <inheritdoc cref="ServiceCollectionExtensions.ConfigureMiddleware{TMiddleware}" />
    public MiddlewareBuilder ConfigureMiddleware<TMiddleware>(Action<MiddlewareDefinition> configure) where TMiddleware : class
    {
        Services.ConfigureMiddleware<TMiddleware>(configure);

        return this;
    }

    public MiddlewareBuilder AddMiddleware<TService, TImplementation>() where TService : class where TImplementation : class, TService
    {
        Services.TryAddScoped<TService, TImplementation>();

        return this;
    }

    public MiddlewareBuilder AddMiddlewareFrom(Assembly assembly)
    {
        return AddMiddlewareFrom([Guard.AgainstNull(assembly)]);
    }

    /// <summary>
    ///     Registers every concrete middleware type (scoped) against its `I{Name}` interface.
    /// </summary>
    public MiddlewareBuilder AddMiddlewareFrom(Assembly[] assemblies)
    {
        foreach (var type in Guard.AgainstNull(assemblies).SelectMany(assembly => assembly.GetTypes()))
        {
            if (type.IsInterface || type.IsAbstract || type.IsGenericTypeDefinition || !IsMiddleware(type))
            {
                continue;
            }

            var interfaceType = type.GetInterfaces().FirstOrDefault(item => item.Name.Equals($"I{type.Name}"));

            if (interfaceType == null)
            {
                throw new InvalidOperationException(string.Format(Resources.MiddlewareInterfaceMissingException, type.Name));
            }

            Services.TryAddScoped(interfaceType, type);
        }

        return this;
    }

    /// <summary>
    ///     Composite middleware (`Middleware{TState}`) are registered using `AddMiddleware{TMiddleware}(Action{MiddlewareDefinition})`.
    /// </summary>
    private static bool IsMiddleware(Type type)
    {
        return !IsComposite(type) && type.GetInterfaces().Any(item => item.IsGenericType && item.GetGenericTypeDefinition() == MiddlewareGenericType);
    }

    private static bool IsComposite(Type type)
    {
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == CompositeGenericType)
            {
                return true;
            }
        }

        return false;
    }
}
