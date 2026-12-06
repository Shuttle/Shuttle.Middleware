using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Middleware;

public class MiddlewareDefinitionProvider(IOptionsMonitor<MiddlewareDefinition> middlewareDefinitions) : IMiddlewareDefinitionProvider
{
    private readonly ConcurrentDictionary<Type, IReadOnlyList<MiddlewareDescriptor>> _middleware = new();

    public IReadOnlyList<MiddlewareDescriptor> GetMiddleware(Type compositeType)
    {
        Guard.AgainstNull(compositeType);

        return _middleware.GetOrAdd(compositeType, Build);
    }

    private IReadOnlyList<MiddlewareDescriptor> Build(Type compositeType)
    {
        // The definition has been validated (`MiddlewareDefinitionValidator`) when it was created; a composite middleware that was
        // neither added nor configured has no definition (and therefore nothing that was validated).
        var definition = Guard.AgainstNull(middlewareDefinitions).Get(MiddlewareDefinition.GetName(compositeType));

        if (definition.Middleware.Count == 0)
        {
            throw new InvalidOperationException(string.Format(Resources.MiddlewareDefinitionEmptyException, compositeType.FullName));
        }

        return definition.Middleware.ToList().AsReadOnly();
    }
}
