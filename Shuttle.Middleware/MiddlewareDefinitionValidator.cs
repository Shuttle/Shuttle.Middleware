using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Middleware;

/// <summary>
///     Validates a middleware definition: the `AddMiddleware` / `ConfigureMiddleware` actions applied without errors, the
///     composite middleware derives from `Middleware&lt;TState&gt;`, there is at least one middleware, each middleware accepts the
///     composite middleware's state, each middleware type has been registered (delegate middleware need no registration) and
///     a terminal middleware is the last middleware.  All errors of a definition are reported together.
/// </summary>
/// <remarks>
///     Validation runs whenever a definition is first created.  `AddMiddleware` and `ConfigureMiddleware` also register
///     the definitions for validation on startup (`ValidateOnStart`), which the host performs when it starts; without a
///     host, call `IStartupValidator.Validate()` after building the service provider.
/// </remarks>
public class MiddlewareDefinitionValidator(IServiceProvider serviceProvider) : IValidateOptions<MiddlewareDefinition>
{
    private static readonly Type CompositeGenericType = typeof(Middleware<>);
    private static readonly Type MiddlewareGenericType = typeof(IMiddleware<>);

    public ValidateOptionsResult Validate(string? name, MiddlewareDefinition options)
    {
        Guard.AgainstNull(options);

        var compositeType = options.MiddlewareType;

        if (compositeType == null)
        {
            return ValidateOptionsResult.Skip;
        }

        var failures = new List<string>(options.Failures);
        var stateType = GetStateType(compositeType);

        if (stateType == null)
        {
            failures.Add(string.Format(Resources.MiddlewareDefinitionTypeException, compositeType.FullName));
        }

        if (options.Middleware.Count == 0)
        {
            failures.Add(string.Format(Resources.MiddlewareDefinitionEmptyException, compositeType.FullName));
        }

        var middlewareType = stateType == null ? null : MiddlewareGenericType.MakeGenericType(stateType);
        var serviceProviderIsService = serviceProvider.GetService<IServiceProviderIsService>();

        for (var index = 0; index < options.Middleware.Count; index++)
        {
            var descriptor = options.Middleware[index];
            var type = descriptor.MiddlewareType;

            if (descriptor.IsTerminal && index < options.Middleware.Count - 1)
            {
                failures.Add(string.Format(Resources.MiddlewareTerminalNotLastException, type.FullName, compositeType.FullName));
            }

            if (middlewareType != null && !middlewareType.IsAssignableFrom(type))
            {
                failures.Add(string.Format(Resources.MiddlewareTypeException, type.FullName, compositeType.FullName, stateType!.Name));
            }

            if (descriptor.IsAnchor && serviceProviderIsService != null && !serviceProviderIsService.IsService(type))
            {
                failures.Add(string.Format(Resources.MiddlewareNotRegisteredException, type.FullName, compositeType.FullName));
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static Type? GetStateType(Type compositeType)
    {
        for (var current = compositeType; current != null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == CompositeGenericType)
            {
                return current.GetGenericArguments()[0];
            }
        }

        return null;
    }
}
